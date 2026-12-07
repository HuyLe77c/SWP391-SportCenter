using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Reports;

/// <summary>
/// Chapter 15: the dashboard and REPORT-001..005. Every number is read from the business tables;
/// nothing is stored or accepted from the client. Period filters are local calendar dates in
/// Asia/Ho_Chi_Minh and are converted to one UTC half-open interval here, so a payment at
/// 00:30 local time still belongs to that local date even though it happened on the previous
/// UTC day. Revenue counts <c>Succeeded</c> payments only and by <c>PaidAt</c>.
/// </summary>
public sealed class ReportService(SportsCenterDbContext db) : IReportService
{
    private const string TimeZoneName = "Asia/Ho_Chi_Minh";
    private const int ExpiringWithinDays = 30;
    private const int OperatingMinutesPerDay = (CentreTime.OperatingEndHour - CentreTime.OperatingStartHour) * 60;
    private static readonly string[] PaymentStatuses = ["Pending", "Succeeded", "Failed", "Expired", "Cancelled"];
    private static readonly string[] PaymentMethods = ["Cash", "BankTransfer"];
    private static readonly string[] OrderTypes = ["Membership", "PTService"];

    public async Task<ReportResult<DashboardResponse>> GetDashboardAsync(
        DashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<DashboardResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        var members = await BuildMemberTotalsAsync(period, cancellationToken);
        var memberships = await BuildMembershipTotalsAsync(period, cancellationToken);
        var revenue = await BuildRevenueTotalsAsync(
            period,
            new RevenueReportQuery(),
            cancellationToken);
        var revenueTotals = revenue.Value!;

        var classes = await BuildClassTotalsAsync(period, null, null, cancellationToken);
        var pt = await BuildPtTotalsAsync(period, cancellationToken);

        var coachIds = await ActiveCoachIdsAsync(cancellationToken);
        var coachSlices = await CoachSessionSlicesAsync(coachIds, period, cancellationToken);
        var assignedSessions = coachSlices
            .GroupBy(slice => (slice.Kind, slice.CoachId, slice.SessionId))
            .Count();

        var response = new DashboardResponse
        {
            From = period.From,
            To = period.To,
            Members = new DashboardResponse.MemberMetrics
            {
                Total = members.Total,
                New = members.New,
                Active = members.Active,
                Inactive = members.Inactive,
                Blocked = members.Blocked,
            },
            Memberships = new DashboardResponse.MembershipMetrics
            {
                Active = memberships.Active,
                ExpiringSoon = memberships.ExpiringSoon,
                Expired = memberships.Expired,
                SoldInPeriod = memberships.SoldInPeriod,
            },
            Revenue = new DashboardResponse.RevenueMetrics
            {
                CollectedAmount = revenueTotals.CollectedAmount,
                SucceededCount = revenueTotals.SucceededCount,
                PendingCount = revenueTotals.PendingCount,
                FailedCount = revenueTotals.FailedCount,
            },
            Classes = new DashboardResponse.ClassMetrics
            {
                TotalClasses = classes.TotalClasses,
                Sessions = classes.TotalSessions,
                CancelledSessions = classes.CancelledSessions,
                UpcomingSessions = classes.UpcomingSessions,
            },
            Bookings = new DashboardResponse.BookingMetrics
            {
                Confirmed = classes.ConfirmedBookings,
                Cancelled = classes.CancelledBookings,
                NoShow = classes.NoShowCount,
                OccupancyRate = classes.OccupancyRate,
            },
            Pt = new DashboardResponse.PtMetrics
            {
                Sessions = pt.Total,
                Completed = pt.Completed,
                Cancelled = pt.Cancelled,
            },
            Coaches = new DashboardResponse.CoachMetrics
            {
                ActiveCoaches = coachIds.Count,
                AssignedSessions = assignedSessions,
                ScheduleUtilizationRate = UtilizationRate(
                    coachSlices,
                    coachIds.Count,
                    period.Days),
            },
        };

        return ReportResults.Success(response);
    }

    public async Task<ReportResult<RevenueReportResponse>> GetRevenueAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<RevenueReportResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        var totals = await BuildRevenueTotalsAsync(period, query, cancellationToken);
        if (!totals.Succeeded)
        {
            return ReportResults.Failure<RevenueReportResponse>(totals.ErrorCode!, totals.Detail!);
        }

        return ReportResults.Success(new RevenueReportResponse
        {
            From = period.From,
            To = period.To,
            CollectedAmount = totals.Value!.CollectedAmount,
            SucceededCount = totals.Value.SucceededCount,
            PendingAmount = totals.Value.PendingAmount,
            PendingCount = totals.Value.PendingCount,
            FailedAmount = totals.Value.FailedAmount,
            FailedCount = totals.Value.FailedCount,
            SalesAmount = totals.Value.SalesAmount,
            SalesCount = totals.Value.SalesCount,
            Rows = totals.Value.Rows,
            ByMethod = totals.Value.ByMethod,
            ByOrderType = totals.Value.ByOrderType,
        });
    }

    public async Task<ReportResult<MemberReportResponse>> GetMembersAsync(
        ReportPeriodQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<MemberReportResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        var members = await BuildMemberTotalsAsync(period, cancellationToken);
        var endedTerms = await db.Memberships
            .AsNoTracking()
            .Where(item => item.EndAt >= period.StartUtc
                && item.EndAt < period.EndUtc
                && item.Status != "Cancelled")
            .Select(item => item.MembershipId)
            .ToListAsync(cancellationToken);

        var renewedTerms = 0;
        if (endedTerms.Count > 0)
        {
            var ended = endedTerms.ToHashSet();
            var successors = await db.Memberships
                .AsNoTracking()
                .Where(item => item.RenewedFromId != null && ended.Contains(item.RenewedFromId.Value))
                .Select(item => item.RenewedFromId!.Value)
                .ToListAsync(cancellationToken);
            renewedTerms = successors.ToHashSet().Count;
        }

        return ReportResults.Success(new MemberReportResponse
        {
            From = period.From,
            To = period.To,
            TotalMembers = members.Total,
            NewMembers = members.New,
            ActiveMembers = members.Active,
            InactiveMembers = members.Inactive,
            BlockedMembers = members.Blocked,
            MembersWithoutActiveMembership = members.WithoutActiveMembership,
            MembersExpiringSoon = members.ExpiringSoon,
            ExpiringWithinDays = ExpiringWithinDays,
            TermsEndedInPeriod = endedTerms.Count,
            TermsRenewed = renewedTerms,
            RenewalRate = Percentage(renewedTerms, endedTerms.Count),
        });
    }

    public async Task<ReportResult<MembershipReportResponse>> GetMembershipsAsync(
        ReportPeriodQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<MembershipReportResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        var memberships = await BuildMembershipTotalsAsync(period, cancellationToken);

        return ReportResults.Success(new MembershipReportResponse
        {
            From = period.From,
            To = period.To,
            TotalSoldCount = memberships.SoldInPeriod,
            TotalSoldValue = memberships.SoldValue,
            RenewedCount = memberships.RenewedInPeriod,
            ActiveCount = memberships.Active,
            SuspendedCount = memberships.Suspended,
            ExpiredCount = memberships.Expired,
            CancelledCount = memberships.Cancelled,
            ByPlan = memberships.ByPlan,
        });
    }

    public async Task<ReportResult<ClassBookingReportResponse>> GetClassesAsync(
        ClassBookingReportQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<ClassBookingReportResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        var classes = await BuildClassTotalsAsync(period, query.ClassId, query.SportId, cancellationToken);

        return ReportResults.Success(new ClassBookingReportResponse
        {
            From = period.From,
            To = period.To,
            TotalClasses = classes.TotalClasses,
            TotalSessions = classes.TotalSessions,
            CancelledSessions = classes.CancelledSessions,
            UpcomingSessions = classes.UpcomingSessions,
            Capacity = classes.Capacity,
            ConfirmedBookings = classes.ConfirmedBookings,
            CancelledBookings = classes.CancelledBookings,
            WaitlistedBookings = 0,
            PresentCount = classes.PresentCount,
            LateCount = classes.LateCount,
            EligibleBookings = classes.EligibleBookings,
            OccupancyRate = classes.OccupancyRate,
            AttendanceRate = classes.AttendanceRate,
            ByClass = classes.ByClass,
        });
    }

    public async Task<ReportResult<CoachReportResponse>> GetCoachesAsync(
        CoachReportQuery query,
        string? actorUserId,
        bool isCenterManager,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolvePeriod(query.From, query.To, out var period, out var detail))
        {
            return ReportResults.Failure<CoachReportResponse>(ReportErrorCodes.PeriodInvalid, detail);
        }

        Guid? ownEmployeeId = null;
        if (!isCenterManager)
        {
            ownEmployeeId = await db.Employees
                .AsNoTracking()
                .Where(item => item.UserId == actorUserId)
                .Select(item => (Guid?)item.EmployeeId)
                .FirstOrDefaultAsync(cancellationToken);

            if (ownEmployeeId is null)
            {
                return ReportResults.Failure<CoachReportResponse>(
                    ReportErrorCodes.Forbidden,
                    "The signed-in account has no employee record, so it has no coach scope.");
            }

            if (query.CoachId is { } requested && requested != ownEmployeeId)
            {
                return ReportResults.Failure<CoachReportResponse>(
                    ReportErrorCodes.Forbidden,
                    "A coach can only read their own report.");
            }
        }

        var targetCoachId = query.CoachId ?? ownEmployeeId;
        List<Guid> coachIds;
        if (targetCoachId is { } target)
        {
            var exists = await db.Employees
                .AsNoTracking()
                .AnyAsync(item => item.EmployeeId == target, cancellationToken);
            if (!exists)
            {
                return ReportResults.Failure<CoachReportResponse>(
                    ReportErrorCodes.CoachNotFound,
                    "The coach employee record was not found.");
            }

            coachIds = [target];
        }
        else
        {
            coachIds = await ActiveCoachIdsAsync(cancellationToken);
        }

        var names = await db.Employees
            .AsNoTracking()
            .Where(item => coachIds.Contains(item.EmployeeId))
            .Select(item => new { item.EmployeeId, item.FullName })
            .ToListAsync(cancellationToken);
        var namesById = names.ToDictionary(item => item.EmployeeId, item => item.FullName);

        var slices = await CoachSessionSlicesAsync(coachIds, period, cancellationToken);
        var rows = coachIds
            .Select(coachId => BuildCoachRow(coachId, namesById.GetValueOrDefault(coachId, string.Empty), slices, period))
            .OrderByDescending(row => row.CoachingMinutes)
            .ToList();

        return ReportResults.Success(new CoachReportResponse
        {
            From = period.From,
            To = period.To,
            ReportedCoachId = targetCoachId,
            ActiveCoachCount = coachIds.Count,
            AssignedClassSessions = rows.Sum(row => row.AssignedClassSessions),
            AssignedPTSessions = rows.Sum(row => row.AssignedPTSessions),
            CompletedSessions = rows.Sum(row => row.CompletedSessions),
            CancelledSessions = rows.Sum(row => row.CancelledSessions),
            TotalCoachingMinutes = rows.Sum(row => row.CoachingMinutes),
            ScheduleUtilizationRate = UtilizationRate(slices, coachIds.Count, period.Days),
            Coaches = rows,
        });
    }

    private async Task<MemberTotals> BuildMemberTotalsAsync(
        Period period,
        CancellationToken cancellationToken)
    {
        var statusCounts = await db.Members
            .AsNoTracking()
            .GroupBy(item => item.Status)
            .Select(group => new StatusCount { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var newMembers = await db.Members
            .AsNoTracking()
            .CountAsync(item => item.CreatedAt >= period.StartUtc && item.CreatedAt < period.EndUtc, cancellationToken);

        var withoutActiveMembership = await db.Members
            .AsNoTracking()
            .CountAsync(
                member => !db.Memberships.Any(link => link.MemberId == member.MemberId && link.Status == "Active"),
                cancellationToken);

        var now = DateTime.UtcNow;
        var horizon = now.AddDays(ExpiringWithinDays);
        var expiringSoon = await db.Memberships
            .AsNoTracking()
            .Where(item => item.Status == "Active" && item.EndAt >= now && item.EndAt < horizon)
            .Select(item => item.MemberId)
            .Distinct()
            .CountAsync(cancellationToken);

        return new MemberTotals
        {
            Total = statusCounts.Sum(item => item.Count),
            New = newMembers,
            Active = CountStatus(statusCounts, "Active"),
            Inactive = CountStatus(statusCounts, "Inactive"),
            Blocked = CountStatus(statusCounts, "Blocked"),
            WithoutActiveMembership = withoutActiveMembership,
            ExpiringSoon = expiringSoon,
        };
    }

    private async Task<MembershipTotals> BuildMembershipTotalsAsync(
        Period period,
        CancellationToken cancellationToken)
    {
        var statusCounts = await db.Memberships
            .AsNoTracking()
            .GroupBy(item => item.Status)
            .Select(group => new StatusCount { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var sold = await db.Memberships
            .AsNoTracking()
            .Where(item => item.CreatedAt >= period.StartUtc && item.CreatedAt < period.EndUtc)
            .GroupBy(item => new { item.PlanId, item.PlanNameAtPurchase })
            .Select(group => new
            {
                group.Key.PlanId,
                group.Key.PlanNameAtPurchase,
                Count = group.Count(),
                Value = group.Sum(item => item.PriceAtPurchase),
                Renewed = group.Count(item => item.RenewedFromId != null),
            })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var horizon = now.AddDays(ExpiringWithinDays);
        var expiringSoon = await db.Memberships
            .AsNoTracking()
            .CountAsync(
                item => item.Status == "Active" && item.EndAt >= now && item.EndAt < horizon,
                cancellationToken);

        return new MembershipTotals
        {
            Active = CountStatus(statusCounts, "Active"),
            Suspended = CountStatus(statusCounts, "Suspended"),
            Expired = CountStatus(statusCounts, "Expired"),
            Cancelled = CountStatus(statusCounts, "Cancelled"),
            ExpiringSoon = expiringSoon,
            SoldInPeriod = sold.Sum(item => item.Count),
            SoldValue = sold.Sum(item => item.Value),
            RenewedInPeriod = sold.Sum(item => item.Renewed),
            ByPlan = sold
                .Select(item => new MembershipPlanRow
                {
                    PlanId = item.PlanId,
                    PlanName = item.PlanNameAtPurchase,
                    SoldCount = item.Count,
                    SoldValue = item.Value,
                })
                .OrderByDescending(item => item.SoldValue)
                .ToList(),
        };
    }

    /// <summary>
    /// REPORT-001. <c>CollectedAmount</c> follows <c>PaidAt</c>; <c>SalesAmount</c> follows the
    /// order date. Pending and failed money is reported as its own figure and never as revenue.
    /// </summary>
    private async Task<ReportResult<RevenueTotals>> BuildRevenueTotalsAsync(
        Period period,
        RevenueReportQuery query,
        CancellationToken cancellationToken)
    {
        var status = Normalize(query.Status, PaymentStatuses);
        if (status is null && !string.IsNullOrWhiteSpace(query.Status))
        {
            return ReportResults.Failure<RevenueTotals>(
                ReportErrorCodes.FilterInvalid,
                $"Unknown payment status '{query.Status}'.");
        }

        var method = Normalize(query.Method, PaymentMethods);
        if (method is null && !string.IsNullOrWhiteSpace(query.Method))
        {
            return ReportResults.Failure<RevenueTotals>(
                ReportErrorCodes.FilterInvalid,
                $"Payment method must be Cash or BankTransfer.");
        }

        var orderType = Normalize(query.OrderType, OrderTypes);
        if (orderType is null && !string.IsNullOrWhiteSpace(query.OrderType))
        {
            return ReportResults.Failure<RevenueTotals>(
                ReportErrorCodes.FilterInvalid,
                $"Unknown service group '{query.OrderType}'.");
        }

        var rows = from payment in db.Payments.AsNoTracking()
                   join order in db.Orders.AsNoTracking() on payment.OrderId equals order.OrderId
                   select new RevenueRow
                   {
                       Payment = payment,
                       OrderCreatedAt = order.CreatedAt,
                       OrderType = order.OrderType,
                   };

        if (method is not null)
        {
            rows = rows.Where(row => row.Payment.Method == method);
        }

        if (orderType is not null)
        {
            rows = rows.Where(row => row.OrderType == orderType);
        }

        if (query.ReceivedByEmployeeId is { } receiverId)
        {
            rows = rows.Where(row => row.Payment.ReceivedBy == receiverId);
        }

        if (query.MemberId is { } memberId)
        {
            rows = rows.Where(row => row.Payment.MemberId == memberId);
        }

        var includeSucceeded = status is null || status == "Succeeded";
        var includePending = status is null || status == "Pending";
        var includeFailed = status is null || status == "Failed";

        List<PaidRow> paid = includeSucceeded
            ? await rows
                .Where(row => row.Payment.Status == "Succeeded"
                    && row.Payment.PaidAt != null
                    && row.Payment.PaidAt >= period.StartUtc
                    && row.Payment.PaidAt < period.EndUtc)
                .Select(row => new PaidRow
                {
                    PaidAt = row.Payment.PaidAt,
                    Amount = row.Payment.Amount,
                    Method = row.Payment.Method,
                    OrderType = row.OrderType,
                })
                .ToListAsync(cancellationToken)
            : [];

        List<SalesRow> sales = includeSucceeded
            ? await rows
                .Where(row => row.Payment.Status == "Succeeded"
                    && row.OrderCreatedAt >= period.StartUtc
                    && row.OrderCreatedAt < period.EndUtc)
                .Select(row => new SalesRow
                {
                    OrderCreatedAt = row.OrderCreatedAt,
                    Amount = row.Payment.Amount,
                })
                .ToListAsync(cancellationToken)
            : [];

        List<decimal> pendingAmounts = includePending
            ? await rows
                .Where(row => row.Payment.Status == "Pending"
                    && row.Payment.CreatedAt >= period.StartUtc
                    && row.Payment.CreatedAt < period.EndUtc)
                .Select(row => row.Payment.Amount)
                .ToListAsync(cancellationToken)
            : [];

        List<decimal> failedAmounts = includeFailed
            ? await rows
                .Where(row => row.Payment.Status == "Failed"
                    && row.Payment.CreatedAt >= period.StartUtc
                    && row.Payment.CreatedAt < period.EndUtc)
                .Select(row => row.Payment.Amount)
                .ToListAsync(cancellationToken)
            : [];

        var collectedByDay = paid
            .Where(row => row.PaidAt is not null)
            .GroupBy(row => CentreTime.LocalDate(row.PaidAt!.Value))
            .ToDictionary(
                group => group.Key,
                group => (Amount: group.Sum(row => row.Amount), Count: group.Count()));
        var salesByDay = sales
            .GroupBy(row => CentreTime.LocalDate(row.OrderCreatedAt))
            .ToDictionary(
                group => group.Key,
                group => (Amount: group.Sum(row => row.Amount), Count: group.Count()));

        var days = collectedByDay.Keys
            .Union(salesByDay.Keys)
            .OrderBy(date => date)
            .Select(date => new RevenueDayRow
            {
                Date = date,
                CollectedAmount = collectedByDay.GetValueOrDefault(date).Amount,
                SucceededCount = collectedByDay.GetValueOrDefault(date).Count,
                SalesAmount = salesByDay.GetValueOrDefault(date).Amount,
                SalesCount = salesByDay.GetValueOrDefault(date).Count,
            })
            .ToList();

        var totals = new RevenueTotals
        {
            CollectedAmount = paid.Sum(row => row.Amount),
            SucceededCount = paid.Count,
            PendingAmount = pendingAmounts.Sum(),
            PendingCount = pendingAmounts.Count,
            FailedAmount = failedAmounts.Sum(),
            FailedCount = failedAmounts.Count,
            SalesAmount = sales.Sum(row => row.Amount),
            SalesCount = sales.Count,
            Rows = days,
            ByMethod = paid
                .GroupBy(row => row.Method)
                .Select(group => new RevenueGroupRow
                {
                    Key = group.Key,
                    Amount = group.Sum(row => row.Amount),
                    Count = group.Count(),
                })
                .OrderByDescending(row => row.Amount)
                .ToList(),
            ByOrderType = paid
                .GroupBy(row => row.OrderType)
                .Select(group => new RevenueGroupRow
                {
                    Key = group.Key,
                    Amount = group.Sum(row => row.Amount),
                    Count = group.Count(),
                })
                .OrderByDescending(row => row.Amount)
                .ToList(),
        };

        return ReportResults.Success(totals);
    }

    /// <summary>
    /// REPORT-004 and the dashboard class/booking group. Cancelled sessions are excluded from the
    /// capacity and from every booking figure; occupancy and attendance are capped at 100%.
    /// </summary>
    private async Task<ClassTotals> BuildClassTotalsAsync(
        Period period,
        Guid? classId,
        Guid? sportId,
        CancellationToken cancellationToken)
    {
        IQueryable<ClassSession> sessionsQuery = db.ClassSessions.AsNoTracking();
        if (sportId is { } sportFilter)
        {
            sessionsQuery =
                from session in sessionsQuery
                join sportClass in db.Classes.AsNoTracking() on session.ClassId equals sportClass.ClassId
                where sportClass.SportId == sportFilter
                select session;
        }

        sessionsQuery = sessionsQuery.Where(session =>
            session.StartAt >= period.StartUtc && session.StartAt < period.EndUtc);

        if (classId is { } classFilter)
        {
            sessionsQuery = sessionsQuery.Where(session => session.ClassId == classFilter);
        }

        var sessions = await sessionsQuery
            .Select(session => new SessionSlice
            {
                SessionId = session.SessionId,
                ClassId = session.ClassId,
                Capacity = session.Capacity,
                Status = session.Status,
                StartAt = session.StartAt,
            })
            .ToListAsync(cancellationToken);

        var liveSessions = sessions.Where(session => session.Status != "Cancelled").ToList();
        var liveSessionIds = liveSessions.Select(session => session.SessionId).ToList();
        var allSessionIds = sessions.Select(session => session.SessionId).ToList();

        List<BookingSlice> bookings = allSessionIds.Count == 0
            ? []
            : await db.Bookings
                .AsNoTracking()
                .Where(booking => allSessionIds.Contains(booking.SessionId))
                .Select(booking => new BookingSlice
                {
                    BookingId = booking.BookingId,
                    SessionId = booking.SessionId,
                    Status = booking.Status,
                })
                .ToListAsync(cancellationToken);

        var sessionById = sessions.ToDictionary(session => session.SessionId);
        var liveBookings = bookings
            .Where(booking => sessionById.TryGetValue(booking.SessionId, out var session)
                && session.Status != "Cancelled"
                && booking.Status == "Confirmed")
            .ToList();
        var liveBookingIds = liveBookings.Select(booking => booking.BookingId).ToList();

        List<AttendanceSlice> attendances = liveBookingIds.Count == 0
            ? []
            : await db.Attendances
                .AsNoTracking()
                .Where(attendance => attendance.BookingId != null && liveBookingIds.Contains(attendance.BookingId.Value))
                .Select(attendance => new AttendanceSlice
                {
                    BookingId = attendance.BookingId,
                    Status = attendance.Status,
                })
                .ToListAsync(cancellationToken);

        var presentCount = attendances.Count(attendance => attendance.Status == "Present");
        var lateCount = attendances.Count(attendance => attendance.Status == "Late");
        var capacity = liveSessions.Sum(session => session.Capacity);

        var classIds = sessions.Select(session => session.ClassId).Distinct().ToList();
        var classNames = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.Classes
                .AsNoTracking()
                .Where(sportClass => classIds.Contains(sportClass.ClassId))
                .Select(sportClass => new { sportClass.ClassId, sportClass.ClassName })
                .ToDictionaryAsync(item => item.ClassId, item => item.ClassName, cancellationToken);

        var attendanceByBooking = attendances
            .Where(attendance => attendance.BookingId is not null)
            .GroupBy(attendance => attendance.BookingId!.Value)
            .ToDictionary(group => group.Key, group => group.First().Status);

        var byClass = sessions
            .GroupBy(session => session.ClassId)
            .Select(group =>
            {
                var groupSessions = group.ToList();
                var groupLiveIds = groupSessions
                    .Where(session => session.Status != "Cancelled")
                    .Select(session => session.SessionId)
                    .ToHashSet();
                var groupBookings = liveBookings
                    .Where(booking => groupLiveIds.Contains(booking.SessionId))
                    .ToList();
                var groupPresent = groupBookings.Count(booking =>
                    attendanceByBooking.TryGetValue(booking.BookingId, out var status)
                    && status is "Present" or "Late");

                return new ClassBookingRow
                {
                    ClassId = group.Key,
                    ClassName = classNames.GetValueOrDefault(group.Key, string.Empty),
                    Sessions = groupSessions.Count,
                    Capacity = groupSessions
                        .Where(session => session.Status != "Cancelled")
                        .Sum(session => session.Capacity),
                    ConfirmedBookings = groupBookings.Count,
                    OccupancyRate = Percentage(
                        groupBookings.Count,
                        groupSessions
                            .Where(session => session.Status != "Cancelled")
                            .Sum(session => session.Capacity)),
                    AttendanceRate = groupBookings.Count == 0
                        ? 0m
                        : Percentage(groupPresent, groupBookings.Count),
                };
            })
            .OrderByDescending(row => row.ConfirmedBookings)
            .ToList();

        var classCountQuery = db.Classes.AsNoTracking();
        if (classId is { } onlyClass)
        {
            classCountQuery = classCountQuery.Where(sportClass => sportClass.ClassId == onlyClass);
        }
        else if (sportId is { } onlySport)
        {
            classCountQuery = classCountQuery.Where(sportClass => sportClass.SportId == onlySport);
        }

        var totalClasses = await classCountQuery.CountAsync(cancellationToken);
        var now = DateTime.UtcNow;

        return new ClassTotals
        {
            TotalClasses = totalClasses,
            TotalSessions = sessions.Count,
            CancelledSessions = sessions.Count(session => session.Status == "Cancelled"),
            UpcomingSessions = sessions.Count(session =>
                session.Status is not ("Cancelled" or "Completed") && session.StartAt >= now),
            Capacity = capacity,
            ConfirmedBookings = liveBookings.Count,
            CancelledBookings = bookings.Count(booking => booking.Status == "Cancelled"),
            PresentCount = presentCount,
            LateCount = lateCount,
            EligibleBookings = liveBookings.Count,
            OccupancyRate = Percentage(liveBookings.Count, capacity),
            AttendanceRate = liveBookings.Count == 0
                ? 0m
                : Percentage(presentCount + lateCount, liveBookings.Count),
            NoShowCount = attendances.Count(attendance => attendance.Status == "NoShow"),
            ByClass = byClass,
        };
    }

    private async Task<PtTotals> BuildPtTotalsAsync(
        Period period,
        CancellationToken cancellationToken)
    {
        var statusCounts = await db.PTSessions
            .AsNoTracking()
            .Where(session => session.StartAt >= period.StartUtc && session.StartAt < period.EndUtc)
            .GroupBy(session => session.Status)
            .Select(group => new StatusCount { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return new PtTotals
        {
            Total = statusCounts.Sum(item => item.Count),
            Completed = CountStatus(statusCounts, "Completed"),
            Cancelled = CountStatus(statusCounts, "Cancelled"),
        };
    }

    private async Task<List<Guid>> ActiveCoachIdsAsync(CancellationToken cancellationToken)
        => await (
                from employee in db.Employees.AsNoTracking()
                join user in db.Users.AsNoTracking() on employee.UserId equals user.Id
                join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
                join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                where employee.Status == "Active" && role.Name == BusinessRoles.Coach
                select employee.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

    private async Task<List<CoachSessionSlice>> CoachSessionSlicesAsync(
        List<Guid> coachIds,
        Period period,
        CancellationToken cancellationToken)
    {
        if (coachIds.Count == 0)
        {
            return [];
        }

        var classSlices = await (
                from assignment in db.ClassCoaches.AsNoTracking()
                join session in db.ClassSessions.AsNoTracking() on assignment.SessionId equals session.SessionId
                where coachIds.Contains(assignment.CoachId)
                    && session.StartAt >= period.StartUtc
                    && session.StartAt < period.EndUtc
                select new CoachSessionSlice
                {
                    CoachId = assignment.CoachId,
                    SessionId = session.SessionId,
                    Kind = "Class",
                    Status = session.Status,
                    StartAt = session.StartAt,
                    EndAt = session.EndAt,
                })
            .ToListAsync(cancellationToken);

        var ptSlices = await db.PTSessions
            .AsNoTracking()
            .Where(session => coachIds.Contains(session.CoachId)
                && session.StartAt >= period.StartUtc
                && session.StartAt < period.EndUtc)
            .Select(session => new CoachSessionSlice
            {
                CoachId = session.CoachId,
                SessionId = session.PTSessionId,
                Kind = "PT",
                Status = session.Status,
                StartAt = session.StartAt,
                EndAt = session.EndAt,
            })
            .ToListAsync(cancellationToken);

        // A session can carry more than one assignment row when the coach was replaced; one
        // session still counts once for the same coach.
        return classSlices
            .Concat(ptSlices)
            .GroupBy(slice => (slice.Kind, slice.CoachId, slice.SessionId))
            .Select(group => group.First())
            .ToList();
    }

    private static CoachMetricRow BuildCoachRow(
        Guid coachId,
        string fullName,
        List<CoachSessionSlice> slices,
        Period period)
    {
        var own = slices.Where(slice => slice.CoachId == coachId).ToList();
        var classSessions = own.Where(slice => slice.Kind == "Class").ToList();
        var ptSessions = own.Where(slice => slice.Kind == "PT").ToList();
        var completed = own.Where(slice => slice.Status == "Completed").ToList();

        return new CoachMetricRow
        {
            CoachId = coachId,
            FullName = fullName,
            AssignedClassSessions = classSessions.Count,
            AssignedPTSessions = ptSessions.Count,
            CompletedSessions = completed.Count,
            CancelledSessions = own.Count(slice => slice.Status == "Cancelled"),
            CoachingMinutes = (int)Math.Round(completed.Sum(slice => (slice.EndAt - slice.StartAt).TotalMinutes)),
            UtilizationRate = Percentage(
                (decimal)own.Where(slice => slice.Status != "Cancelled")
                    .Sum(slice => (slice.EndAt - slice.StartAt).TotalMinutes),
                period.Days * OperatingMinutesPerDay),
        };
    }

    private static decimal UtilizationRate(
        List<CoachSessionSlice> slices,
        int coachCount,
        int days)
        => Percentage(
            (decimal)slices.Where(slice => slice.Status != "Cancelled")
                .Sum(slice => (slice.EndAt - slice.StartAt).TotalMinutes),
            coachCount * days * OperatingMinutesPerDay);

    private static bool TryResolvePeriod(
        DateOnly? from,
        DateOnly? to,
        out Period period,
        out string detail)
    {
        var localToday = CentreTime.LocalDate(DateTime.UtcNow);
        var endDate = to ?? localToday;
        var startDate = from ?? new DateOnly(endDate.Year, endDate.Month, 1);

        if (endDate == DateOnly.MaxValue)
        {
            period = default;
            detail = "'to' must be earlier than 9999-12-31 to form an exclusive upper bound.";
            return false;
        }

        if (startDate > endDate)
        {
            period = default;
            detail = "'from' cannot be later than 'to'.";
            return false;
        }

        period = new Period(
            startDate,
            endDate,
            CentreTime.LocalDayStartUtc(startDate),
            CentreTime.LocalDayStartUtc(endDate.AddDays(1)));
        detail = string.Empty;
        return true;
    }

    private static string? Normalize(string? value, string[] known)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return known.FirstOrDefault(item => string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static int CountStatus(List<StatusCount> counts, string status)
        => counts.Where(item => item.Status == status).Sum(item => item.Count);

    private static decimal Percentage(decimal numerator, decimal denominator)
    {
        if (denominator <= 0)
        {
            return 0m;
        }

        var value = Math.Round(numerator * 100m / denominator, 2, MidpointRounding.AwayFromZero);
        return value > 100m ? 100m : value;
    }

    private readonly record struct Period(
        DateOnly From,
        DateOnly To,
        DateTime StartUtc,
        DateTime EndUtc)
    {
        public int Days => To.DayNumber - From.DayNumber + 1;
    }

    private sealed class MemberTotals
    {
        public int Total { get; init; }
        public int New { get; init; }
        public int Active { get; init; }
        public int Inactive { get; init; }
        public int Blocked { get; init; }
        public int WithoutActiveMembership { get; init; }
        public int ExpiringSoon { get; init; }
    }

    private sealed class MembershipTotals
    {
        public int Active { get; init; }
        public int Suspended { get; init; }
        public int Expired { get; init; }
        public int Cancelled { get; init; }
        public int ExpiringSoon { get; init; }
        public int SoldInPeriod { get; init; }
        public decimal SoldValue { get; init; }
        public int RenewedInPeriod { get; init; }
        public List<MembershipPlanRow> ByPlan { get; init; } = [];
    }

    private sealed class RevenueTotals
    {
        public decimal CollectedAmount { get; init; }
        public int SucceededCount { get; init; }
        public decimal PendingAmount { get; init; }
        public int PendingCount { get; init; }
        public decimal FailedAmount { get; init; }
        public int FailedCount { get; init; }
        public decimal SalesAmount { get; init; }
        public int SalesCount { get; init; }
        public List<RevenueDayRow> Rows { get; init; } = [];
        public List<RevenueGroupRow> ByMethod { get; init; } = [];
        public List<RevenueGroupRow> ByOrderType { get; init; } = [];
    }

    private sealed class ClassTotals
    {
        public int TotalClasses { get; init; }
        public int TotalSessions { get; init; }
        public int CancelledSessions { get; init; }
        public int UpcomingSessions { get; init; }
        public int Capacity { get; init; }
        public int ConfirmedBookings { get; init; }
        public int CancelledBookings { get; init; }
        public int PresentCount { get; init; }
        public int LateCount { get; init; }
        public int EligibleBookings { get; init; }
        public int NoShowCount { get; init; }
        public decimal OccupancyRate { get; init; }
        public decimal AttendanceRate { get; init; }
        public List<ClassBookingRow> ByClass { get; init; } = [];
    }

    private sealed class PtTotals
    {
        public int Total { get; init; }
        public int Completed { get; init; }
        public int Cancelled { get; init; }
    }

    private sealed class StatusCount
    {
        public string Status { get; init; } = string.Empty;
        public int Count { get; init; }
    }

    private sealed class RevenueRow
    {
        public Payment Payment { get; init; } = null!;
        public DateTime OrderCreatedAt { get; init; }
        public string OrderType { get; init; } = string.Empty;
    }

    private sealed class PaidRow
    {
        public DateTime? PaidAt { get; init; }
        public decimal Amount { get; init; }
        public string Method { get; init; } = string.Empty;
        public string OrderType { get; init; } = string.Empty;
    }

    private sealed class SalesRow
    {
        public DateTime OrderCreatedAt { get; init; }
        public decimal Amount { get; init; }
    }

    private sealed class SessionSlice
    {
        public Guid SessionId { get; init; }
        public Guid ClassId { get; init; }
        public int Capacity { get; init; }
        public string Status { get; init; } = string.Empty;
        public DateTime StartAt { get; init; }
    }

    private sealed class BookingSlice
    {
        public Guid BookingId { get; init; }
        public Guid SessionId { get; init; }
        public string Status { get; init; } = string.Empty;
    }

    private sealed class AttendanceSlice
    {
        public Guid? BookingId { get; init; }
        public string Status { get; init; } = string.Empty;
    }

    private sealed class CoachSessionSlice
    {
        public Guid CoachId { get; init; }
        public Guid SessionId { get; init; }
        public string Kind { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public DateTime StartAt { get; init; }
        public DateTime EndAt { get; init; }
    }
}
