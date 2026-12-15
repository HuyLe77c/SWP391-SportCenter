-- ============================================================================

-- SportHub Cloud SQL Server Full Schema Bundle (29 Tables + All Patches)

-- Ready to execute directly on MonsterASP.NET / Azure SQL / Any Cloud MSSQL DB

-- ============================================================================

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Seven ASP.NET Core Identity tables mapped to short names. ApplicationUser adds account status.
CREATE TABLE dbo.Users (
    Id nvarchar(450) NOT NULL CONSTRAINT PK_AspNetUsers PRIMARY KEY,
    UserName nvarchar(256) NULL,
    NormalizedUserName nvarchar(256) NULL,
    Email nvarchar(256) NULL,
    NormalizedEmail nvarchar(256) NULL,
    EmailConfirmed bit NOT NULL CONSTRAINT DF_Users_EmailConfirmed DEFAULT 0,
    PasswordHash nvarchar(max) NULL,
    SecurityStamp nvarchar(max) NULL,
    ConcurrencyStamp nvarchar(max) NULL,
    PhoneNumber nvarchar(max) NULL,
    PhoneNumberConfirmed bit NOT NULL CONSTRAINT DF_Users_PhoneConfirmed DEFAULT 0,
    TwoFactorEnabled bit NOT NULL CONSTRAINT DF_Users_TwoFactor DEFAULT 0,
    LockoutEnd datetimeoffset(7) NULL,
    LockoutEnabled bit NOT NULL CONSTRAINT DF_Users_LockoutEnabled DEFAULT 0,
    AccessFailedCount int NOT NULL CONSTRAINT DF_Users_AccessFailed DEFAULT 0,
    AccountStatus varchar(12) NOT NULL CONSTRAINT DF_Users_Status DEFAULT 'Active',
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
    Version rowversion NOT NULL,
    CONSTRAINT CK_Users_Status CHECK (AccountStatus IN ('Pending','Active','Locked','Disabled','Archived'))
);
CREATE UNIQUE INDEX UserNameIndex ON dbo.Users(NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
CREATE INDEX EmailIndex ON dbo.Users(NormalizedEmail);

CREATE TABLE dbo.Roles (
    Id nvarchar(450) NOT NULL CONSTRAINT PK_AspNetRoles PRIMARY KEY,
    Name nvarchar(256) NULL,
    NormalizedName nvarchar(256) NULL,
    ConcurrencyStamp nvarchar(max) NULL
);
CREATE UNIQUE INDEX RoleNameIndex ON dbo.Roles(NormalizedName) WHERE NormalizedName IS NOT NULL;

CREATE TABLE dbo.UserRoles (
    UserId nvarchar(450) NOT NULL,
    RoleId nvarchar(450) NOT NULL,
    CONSTRAINT PK_AspNetUserRoles PRIMARY KEY (UserId, RoleId),
    CONSTRAINT FK_UserRoles_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    CONSTRAINT FK_UserRoles_Role FOREIGN KEY (RoleId) REFERENCES dbo.Roles(Id) ON DELETE CASCADE
);
CREATE INDEX IX_UserRoles_RoleId ON dbo.UserRoles(RoleId);

CREATE TABLE dbo.UserClaims (
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetUserClaims PRIMARY KEY,
    UserId nvarchar(450) NOT NULL,
    ClaimType nvarchar(max) NULL,
    ClaimValue nvarchar(max) NULL,
    CONSTRAINT FK_UserClaims_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE
);
CREATE INDEX IX_UserClaims_UserId ON dbo.UserClaims(UserId);

CREATE TABLE dbo.UserLogins (
    LoginProvider nvarchar(450) NOT NULL,
    ProviderKey nvarchar(450) NOT NULL,
    ProviderDisplayName nvarchar(max) NULL,
    UserId nvarchar(450) NOT NULL,
    CONSTRAINT PK_AspNetUserLogins PRIMARY KEY (LoginProvider, ProviderKey),
    CONSTRAINT FK_UserLogins_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE
);
CREATE INDEX IX_UserLogins_UserId ON dbo.UserLogins(UserId);

CREATE TABLE dbo.UserTokens (
    UserId nvarchar(450) NOT NULL,
    LoginProvider nvarchar(450) NOT NULL,
    Name nvarchar(450) NOT NULL,
    Value nvarchar(max) NULL,
    CONSTRAINT PK_AspNetUserTokens PRIMARY KEY (UserId, LoginProvider, Name),
    CONSTRAINT FK_UserTokens_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE
);

CREATE TABLE dbo.RoleClaims (
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_AspNetRoleClaims PRIMARY KEY,
    RoleId nvarchar(450) NOT NULL,
    ClaimType nvarchar(max) NULL,
    ClaimValue nvarchar(max) NULL,
    CONSTRAINT FK_RoleClaims_Role FOREIGN KEY (RoleId) REFERENCES dbo.Roles(Id) ON DELETE CASCADE
);
CREATE INDEX IX_RoleClaims_RoleId ON dbo.RoleClaims(RoleId);

-- One Member profile may exist before account activation.
CREATE TABLE dbo.Members (
    MemberId uniqueidentifier NOT NULL CONSTRAINT DF_Members_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Members PRIMARY KEY,
    MemberNumber nvarchar(30) NOT NULL,
    UserId nvarchar(450) NULL,
    FullName nvarchar(150) NOT NULL,
    DateOfBirth date NULL,
    Gender nvarchar(20) NULL,
    Email nvarchar(256) NULL,
    PhoneNumber nvarchar(20) NOT NULL,
    Address nvarchar(500) NULL,
    EmergencyContactName nvarchar(150) NULL,
    EmergencyContactPhone nvarchar(20) NULL,
    Status varchar(10) NOT NULL CONSTRAINT DF_Members_Status DEFAULT 'Active',
    Notes nvarchar(1000) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Members_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    UpdatedAt datetime2(3) NULL,
    UpdatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Members_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Members_Status CHECK (Status IN ('Active','Inactive','Blocked')),
    CONSTRAINT CK_Members_Name CHECK (LEN(TRIM(FullName)) > 0),
    CONSTRAINT CK_Members_Phone CHECK (LEN(TRIM(PhoneNumber)) > 0)
);
CREATE UNIQUE INDEX UX_Members_Code ON dbo.Members(MemberNumber);
CREATE UNIQUE INDEX UX_Members_User ON dbo.Members(UserId) WHERE UserId IS NOT NULL;
CREATE INDEX IX_Members_Search ON dbo.Members(Status, FullName, MemberId);

-- Coach fields live on Employees. Backend checks Coach role and Active status.
CREATE TABLE dbo.Employees (
    EmployeeId uniqueidentifier NOT NULL CONSTRAINT DF_Employees_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Employees PRIMARY KEY,
    EmployeeNumber nvarchar(30) NOT NULL,
    UserId nvarchar(450) NOT NULL,
    FullName nvarchar(150) NOT NULL,
    PhoneNumber nvarchar(20) NOT NULL,
    Email nvarchar(256) NOT NULL,
    Position nvarchar(100) NOT NULL,
    HireDate date NULL,
    Status varchar(12) NOT NULL CONSTRAINT DF_Employees_Status DEFAULT 'Active',
    Biography nvarchar(max) NULL,
    Specialization nvarchar(500) NULL,
    YearsOfExperience int NULL,
    Certification nvarchar(max) NULL,
    IsPublic bit NOT NULL CONSTRAINT DF_Employees_Public DEFAULT 0,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    UpdatedAt datetime2(3) NULL,
    UpdatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Employees_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Employees_Status CHECK (Status IN ('Active','Inactive','Terminated')),
    CONSTRAINT CK_Employees_Experience CHECK (YearsOfExperience IS NULL OR YearsOfExperience >= 0)
);
CREATE UNIQUE INDEX UX_Employees_Code ON dbo.Employees(EmployeeNumber);
CREATE UNIQUE INDEX UX_Employees_User ON dbo.Employees(UserId);
CREATE INDEX IX_Employees_Status ON dbo.Employees(Status, Position);

CREATE TABLE dbo.Activities (
    ActivityId uniqueidentifier NOT NULL CONSTRAINT DF_Catalog_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_CatalogItems PRIMARY KEY,
    ActivityType varchar(10) NOT NULL,
    Code nvarchar(30) NOT NULL,
    Name nvarchar(150) NOT NULL,
    Description nvarchar(2000) NULL,
    Instructions nvarchar(max) NULL,
    IsActive bit NOT NULL CONSTRAINT DF_Catalog_Active DEFAULT 1,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Catalog_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    CONSTRAINT CK_Catalog_Type CHECK (ActivityType IN ('Sport','Exercise'))
);
CREATE UNIQUE INDEX UX_Catalog_TypeCode ON dbo.Activities(ActivityType, Code);
CREATE INDEX IX_Catalog_Public ON dbo.Activities(ActivityType, IsActive, Name);

-- BenefitsJson contains typed rights (Class, PT, allowed sport, time restrictions).
CREATE TABLE dbo.Plans (
    PlanId uniqueidentifier NOT NULL CONSTRAINT DF_Plans_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_MembershipPlans PRIMARY KEY,
    Code nvarchar(30) NOT NULL,
    Name nvarchar(150) NOT NULL,
    Description nvarchar(1000) NULL,
    Price decimal(18,2) NOT NULL,
    DurationValue int NOT NULL,
    DurationUnit varchar(5) NOT NULL,
    BenefitsJson nvarchar(max) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_Plans_Active DEFAULT 1,
    EffectiveFrom datetime2(3) NULL,
    EffectiveTo datetime2(3) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Plans_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    UpdatedAt datetime2(3) NULL,
    UpdatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT CK_Plans_Price CHECK (Price >= 0),
    CONSTRAINT CK_Plans_Duration CHECK (DurationValue > 0 AND DurationUnit IN ('Day','Month','Year')),
    CONSTRAINT CK_Plans_Dates CHECK (EffectiveTo IS NULL OR EffectiveFrom IS NULL OR EffectiveTo > EffectiveFrom),
    CONSTRAINT CK_Plans_BenefitsJson CHECK (ISJSON(BenefitsJson) = 1)
);
CREATE UNIQUE INDEX UX_Plans_Code ON dbo.Plans(Code);

CREATE TABLE dbo.Orders (
    OrderId uniqueidentifier NOT NULL CONSTRAINT DF_Orders_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Orders PRIMARY KEY,
    OrderNumber nvarchar(30) NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    PlanId uniqueidentifier NULL,
    OrderType varchar(12) NOT NULL,
    Subtotal decimal(18,2) NOT NULL,
    DiscountAmount decimal(18,2) NOT NULL CONSTRAINT DF_Orders_Discount DEFAULT 0,
    TaxAmount decimal(18,2) NOT NULL CONSTRAINT DF_Orders_Tax DEFAULT 0,
    TotalAmount AS (Subtotal - DiscountAmount + TaxAmount) PERSISTED,
    Status varchar(14) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT 'PendingPayment',
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Orders_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    UpdatedAt datetime2(3) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Orders_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Orders_Plan FOREIGN KEY (PlanId) REFERENCES dbo.Plans(PlanId),
    CONSTRAINT CK_Orders_Amounts CHECK (Subtotal >= 0 AND DiscountAmount >= 0 AND TaxAmount >= 0 AND Subtotal >= DiscountAmount),
    CONSTRAINT CK_Orders_Type CHECK (OrderType IN ('Membership','PTService')),
    CONSTRAINT CK_Orders_Plan CHECK (OrderType <> 'Membership' OR PlanId IS NOT NULL),
    CONSTRAINT CK_Orders_Status CHECK (Status IN ('Draft','PendingPayment','Paid','Cancelled'))
);
CREATE UNIQUE INDEX UX_Orders_Code ON dbo.Orders(OrderNumber);
CREATE INDEX IX_Orders_MemberDate ON dbo.Orders(MemberId, CreatedAt DESC);

CREATE TABLE dbo.Payments (
    PaymentId uniqueidentifier NOT NULL CONSTRAINT DF_Payments_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Payments PRIMARY KEY,
    PaymentNumber nvarchar(30) NOT NULL,
    OrderId uniqueidentifier NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    Amount decimal(18,2) NOT NULL,
    Currency char(3) NOT NULL CONSTRAINT DF_Payments_Currency DEFAULT 'VND',
    Method varchar(4) NOT NULL CONSTRAINT DF_Payments_Method DEFAULT 'Cash',
    Status varchar(10) NOT NULL CONSTRAINT DF_Payments_Status DEFAULT 'Pending',
    PaidAt datetime2(3) NULL,
    ReceivedBy uniqueidentifier NULL,
    ReceiptCode nvarchar(30) NULL,
    ReceiptTime datetime2(3) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT SYSUTCDATETIME(),
    Version rowversion NOT NULL,
    CONSTRAINT FK_Payments_Order FOREIGN KEY (OrderId) REFERENCES dbo.Orders(OrderId),
    CONSTRAINT FK_Payments_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Payments_Receiver FOREIGN KEY (ReceivedBy) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT CK_Payments_Amount CHECK (Amount >= 0),
    CONSTRAINT CK_Payments_Currency CHECK (Currency = 'VND'),
    CONSTRAINT CK_Payments_Method CHECK (Method = 'Cash'),
    CONSTRAINT CK_Payments_Status CHECK (Status IN ('Pending','Succeeded','Failed','Expired','Cancelled')),
    CONSTRAINT CK_Payments_PaidAt CHECK (Status <> 'Succeeded' OR (PaidAt IS NOT NULL AND ReceivedBy IS NOT NULL))
);
CREATE UNIQUE INDEX UX_Payments_Code ON dbo.Payments(PaymentNumber);
CREATE UNIQUE INDEX UX_Payments_Receipt ON dbo.Payments(ReceiptCode) WHERE ReceiptCode IS NOT NULL;
CREATE UNIQUE INDEX UX_Payments_OneSuccessPerOrder ON dbo.Payments(OrderId) WHERE Status = 'Succeeded';
CREATE INDEX IX_Payments_Revenue ON dbo.Payments(Status, PaidAt) INCLUDE (Amount, Method);

-- Membership is created only after successful Payment. Scheduled is a paid renewal not yet effective.
CREATE TABLE dbo.Memberships (
    MembershipId uniqueidentifier NOT NULL CONSTRAINT DF_Memberships_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Memberships PRIMARY KEY,
    MembershipNumber nvarchar(30) NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    PlanId uniqueidentifier NOT NULL,
    PaymentId uniqueidentifier NOT NULL,
    RenewedFromId uniqueidentifier NULL,
    PlanNameAtPurchase nvarchar(150) NOT NULL,
    PriceAtPurchase decimal(18,2) NOT NULL,
    BenefitsAtPurchaseJson nvarchar(max) NOT NULL,
    StartAt datetime2(3) NOT NULL,
    EndAt datetime2(3) NOT NULL,
    Status varchar(10) NOT NULL,
    PauseStartAt datetime2(3) NULL,
    PauseEndAt datetime2(3) NULL,
    PauseReason nvarchar(500) NULL,
    PauseApprovedBy nvarchar(450) NULL,
    PauseApprovedAt datetime2(3) NULL,
    CancelledAt datetime2(3) NULL,
    CancellationReason nvarchar(500) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Memberships_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Memberships_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Memberships_Plan FOREIGN KEY (PlanId) REFERENCES dbo.Plans(PlanId),
    CONSTRAINT FK_Memberships_Payment FOREIGN KEY (PaymentId) REFERENCES dbo.Payments(PaymentId),
    CONSTRAINT FK_Memberships_Previous FOREIGN KEY (RenewedFromId) REFERENCES dbo.Memberships(MembershipId),
    CONSTRAINT FK_Memberships_PauseApprover FOREIGN KEY (PauseApprovedBy) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Memberships_Dates CHECK (EndAt > StartAt),
    CONSTRAINT CK_Memberships_Price CHECK (PriceAtPurchase >= 0),
    CONSTRAINT CK_Memberships_Status CHECK (Status IN ('Scheduled','Active','Suspended','Expired','Cancelled')),
    CONSTRAINT CK_Memberships_Benefits CHECK (ISJSON(BenefitsAtPurchaseJson) = 1),
    CONSTRAINT CK_Memberships_Pause CHECK (
        (PauseStartAt IS NULL AND PauseEndAt IS NULL AND PauseReason IS NULL AND PauseApprovedBy IS NULL AND PauseApprovedAt IS NULL)
        OR (PauseStartAt IS NOT NULL AND PauseEndAt IS NOT NULL AND PauseReason IS NOT NULL AND PauseApprovedBy IS NOT NULL AND PauseApprovedAt IS NOT NULL
            AND PauseEndAt > PauseStartAt AND PauseEndAt <= DATEADD(DAY, 30, PauseStartAt)))
);
CREATE UNIQUE INDEX UX_Memberships_Code ON dbo.Memberships(MembershipNumber);
CREATE UNIQUE INDEX UX_Memberships_Payment ON dbo.Memberships(PaymentId);
CREATE UNIQUE INDEX UX_Memberships_Current ON dbo.Memberships(MemberId) WHERE Status IN ('Active','Suspended');
CREATE INDEX IX_Memberships_MemberDate ON dbo.Memberships(MemberId, StartAt, EndAt);
CREATE INDEX IX_Memberships_Expiration ON dbo.Memberships(Status, EndAt);

CREATE TABLE dbo.Classes (
    ClassId uniqueidentifier NOT NULL CONSTRAINT DF_Classes_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Classes PRIMARY KEY,
    ClassNumber nvarchar(30) NOT NULL,
    SportId uniqueidentifier NOT NULL,
    ClassName nvarchar(150) NOT NULL,
    Description nvarchar(2000) NULL,
    Level nvarchar(50) NULL,
    MaxMembers int NOT NULL,
    DurationMinutes int NOT NULL,
    Status varchar(10) NOT NULL CONSTRAINT DF_Classes_Status DEFAULT 'Draft',
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Classes_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Classes_Sport FOREIGN KEY (SportId) REFERENCES dbo.Activities(ActivityId),
    CONSTRAINT CK_Classes_Capacity CHECK (MaxMembers > 0),
    CONSTRAINT CK_Classes_Duration CHECK (DurationMinutes > 0),
    CONSTRAINT CK_Classes_Status CHECK (Status IN ('Draft','Published','Paused','Archived'))
);
CREATE UNIQUE INDEX UX_Classes_Code ON dbo.Classes(ClassNumber);
CREATE INDEX IX_Classes_SportStatus ON dbo.Classes(SportId, Status);

CREATE TABLE dbo.ClassSessions (
    SessionId uniqueidentifier NOT NULL CONSTRAINT DF_Sessions_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_ClassSessions PRIMARY KEY,
    ClassId uniqueidentifier NOT NULL,
    StartAt datetime2(3) NOT NULL,
    EndAt datetime2(3) NOT NULL,
    Capacity int NOT NULL,
    Location nvarchar(150) NULL,
    Status varchar(12) NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT 'Scheduled',
    Notes nvarchar(1000) NULL,
    AttendanceLockedAt datetime2(3) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Sessions_Class FOREIGN KEY (ClassId) REFERENCES dbo.Classes(ClassId),
    CONSTRAINT CK_Sessions_Dates CHECK (EndAt > StartAt),
    CONSTRAINT CK_Sessions_Capacity CHECK (Capacity > 0),
    CONSTRAINT CK_Sessions_Status CHECK (Status IN ('Scheduled','Open','Full','InProgress','Completed','Cancelled'))
);
CREATE INDEX IX_Sessions_Start ON dbo.ClassSessions(StartAt, Status) INCLUDE (ClassId, Capacity);
CREATE INDEX IX_Sessions_Class ON dbo.ClassSessions(ClassId, StartAt);

CREATE TABLE dbo.ClassCoaches (
    ClassCoachId uniqueidentifier NOT NULL CONSTRAINT DF_Assignments_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_CoachAssignments PRIMARY KEY,
    SessionId uniqueidentifier NOT NULL,
    CoachId uniqueidentifier NOT NULL,
    AssignedAt datetime2(3) NOT NULL CONSTRAINT DF_Assignments_At DEFAULT SYSUTCDATETIME(),
    AssignedBy nvarchar(450) NULL,
    EndedAt datetime2(3) NULL,
    EndReason nvarchar(500) NULL,
    CONSTRAINT FK_Assignments_Session FOREIGN KEY (SessionId) REFERENCES dbo.ClassSessions(SessionId),
    CONSTRAINT FK_Assignments_Coach FOREIGN KEY (CoachId) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT FK_Assignments_Actor FOREIGN KEY (AssignedBy) REFERENCES dbo.Users(Id)
);
CREATE UNIQUE INDEX UX_Assignments_Current ON dbo.ClassCoaches(SessionId, CoachId) WHERE EndedAt IS NULL;
CREATE INDEX IX_Assignments_Coach ON dbo.ClassCoaches(CoachId, EndedAt, SessionId);

CREATE TABLE dbo.Bookings (
    BookingId uniqueidentifier NOT NULL CONSTRAINT DF_Bookings_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Bookings PRIMARY KEY,
    BookingNumber nvarchar(30) NOT NULL,
    SessionId uniqueidentifier NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    MembershipId uniqueidentifier NOT NULL,
    Status varchar(10) NOT NULL CONSTRAINT DF_Bookings_Status DEFAULT 'Confirmed',
    BookedAt datetime2(3) NOT NULL CONSTRAINT DF_Bookings_At DEFAULT SYSUTCDATETIME(),
    CancelledAt datetime2(3) NULL,
    CancelledBy nvarchar(450) NULL,
    CancellationReason nvarchar(500) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Bookings_Session FOREIGN KEY (SessionId) REFERENCES dbo.ClassSessions(SessionId),
    CONSTRAINT FK_Bookings_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Bookings_Membership FOREIGN KEY (MembershipId) REFERENCES dbo.Memberships(MembershipId),
    CONSTRAINT FK_Bookings_CancelledBy FOREIGN KEY (CancelledBy) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN ('Confirmed','Cancelled')),
    CONSTRAINT CK_Bookings_Cancel CHECK (Status <> 'Cancelled' OR (CancelledAt IS NOT NULL AND CancelledBy IS NOT NULL AND CancellationReason IS NOT NULL))
);
CREATE UNIQUE INDEX UX_Bookings_Code ON dbo.Bookings(BookingNumber);
CREATE UNIQUE INDEX UX_Bookings_Confirmed ON dbo.Bookings(MemberId, SessionId) WHERE Status = 'Confirmed';
CREATE INDEX IX_Bookings_Capacity ON dbo.Bookings(SessionId, Status);
CREATE INDEX IX_Bookings_Member ON dbo.Bookings(MemberId, BookedAt DESC);

CREATE TABLE dbo.PTSessions (
    PTSessionId uniqueidentifier NOT NULL CONSTRAINT DF_PT_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_PTSessions PRIMARY KEY,
    PTNumber nvarchar(30) NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    CoachId uniqueidentifier NOT NULL,
    MembershipId uniqueidentifier NOT NULL,
    StartAt datetime2(3) NOT NULL,
    EndAt datetime2(3) NOT NULL,
    Status varchar(12) NOT NULL CONSTRAINT DF_PT_Status DEFAULT 'Confirmed',
    BookedAt datetime2(3) NOT NULL CONSTRAINT DF_PT_BookedAt DEFAULT SYSUTCDATETIME(),
    CancelledAt datetime2(3) NULL,
    CancelledBy nvarchar(450) NULL,
    CancellationReason nvarchar(500) NULL,
    Location nvarchar(150) NULL,
    Notes nvarchar(1000) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_PT_CreatedAt DEFAULT SYSUTCDATETIME(),
    Version rowversion NOT NULL,
    CONSTRAINT FK_PT_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_PT_Coach FOREIGN KEY (CoachId) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT FK_PT_Membership FOREIGN KEY (MembershipId) REFERENCES dbo.Memberships(MembershipId),
    CONSTRAINT FK_PT_CancelledBy FOREIGN KEY (CancelledBy) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_PT_Dates CHECK (EndAt > StartAt),
    CONSTRAINT CK_PT_Status CHECK (Status IN ('Confirmed','Cancelled','InProgress','Completed','NoShow')),
    CONSTRAINT CK_PT_Cancel CHECK (Status <> 'Cancelled' OR (CancelledAt IS NOT NULL AND CancelledBy IS NOT NULL AND CancellationReason IS NOT NULL))
);
CREATE UNIQUE INDEX UX_PT_Code ON dbo.PTSessions(PTNumber);
CREATE INDEX IX_PT_CoachTime ON dbo.PTSessions(CoachId, StartAt, EndAt, Status);
CREATE INDEX IX_PT_MemberTime ON dbo.PTSessions(MemberId, StartAt, EndAt, Status);

CREATE TABLE dbo.Attendances (
    AttendanceId uniqueidentifier NOT NULL CONSTRAINT DF_Attendance_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Attendances PRIMARY KEY,
    MemberId uniqueidentifier NOT NULL,
    BookingId uniqueidentifier NULL,
    PTSessionId uniqueidentifier NULL,
    Status varchar(8) NOT NULL,
    CheckInAt datetime2(3) NULL,
    CheckOutAt datetime2(3) NULL,
    RecordedBy nvarchar(450) NOT NULL,
    RecordedAt datetime2(3) NOT NULL CONSTRAINT DF_Attendance_At DEFAULT SYSUTCDATETIME(),
    Notes nvarchar(500) NULL,
    IsLocked bit NOT NULL CONSTRAINT DF_Attendance_Locked DEFAULT 0,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Attendance_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Attendance_Booking FOREIGN KEY (BookingId) REFERENCES dbo.Bookings(BookingId),
    CONSTRAINT FK_Attendance_PT FOREIGN KEY (PTSessionId) REFERENCES dbo.PTSessions(PTSessionId),
    CONSTRAINT FK_Attendance_Recorder FOREIGN KEY (RecordedBy) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Attendance_OneSource CHECK ((BookingId IS NOT NULL AND PTSessionId IS NULL) OR (BookingId IS NULL AND PTSessionId IS NOT NULL)),
    CONSTRAINT CK_Attendance_Status CHECK (Status IN ('Present','Absent','Late','Excused','NoShow')),
    CONSTRAINT CK_Attendance_Checkout CHECK (CheckOutAt IS NULL OR (CheckInAt IS NOT NULL AND CheckOutAt >= CheckInAt))
);
CREATE UNIQUE INDEX UX_Attendance_Booking ON dbo.Attendances(BookingId) WHERE BookingId IS NOT NULL;
CREATE UNIQUE INDEX UX_Attendance_PT ON dbo.Attendances(PTSessionId) WHERE PTSessionId IS NOT NULL;
CREATE INDEX IX_Attendance_Member ON dbo.Attendances(MemberId, RecordedAt DESC);

-- Every credit mutation is append-only. A reference can reserve, consume and release once each.
CREATE TABLE dbo.CreditHistory (
    CreditChangeId uniqueidentifier NOT NULL CONSTRAINT DF_Credit_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_CreditLedger PRIMARY KEY,
    MembershipId uniqueidentifier NOT NULL,
    MemberId uniqueidentifier NOT NULL,
    CreditType varchar(5) NOT NULL,
    SourceType varchar(10) NOT NULL,
    SourceId uniqueidentifier NOT NULL,
    ChangeType varchar(7) NOT NULL,
    Credits int NOT NULL,
    Reason nvarchar(500) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Credit_At DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    CONSTRAINT FK_Credit_Membership FOREIGN KEY (MembershipId) REFERENCES dbo.Memberships(MembershipId),
    CONSTRAINT FK_Credit_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT CK_Credit_Type CHECK (CreditType IN ('Class','PT')),
    CONSTRAINT CK_Credit_Reference CHECK (SourceType IN ('Membership','Booking','PTSession','Attendance')),
    CONSTRAINT CK_Credit_Action CHECK (ChangeType IN ('Grant','Reserve','Consume','Release','Adjust')),
    CONSTRAINT CK_Credit_Quantity CHECK (Credits > 0),
    CONSTRAINT CK_Credit_AdjustReason CHECK (ChangeType <> 'Adjust' OR Reason IS NOT NULL)
);
CREATE UNIQUE INDEX UX_Credit_OneEffect ON dbo.CreditHistory(MembershipId, CreditType, SourceType, SourceId, ChangeType)
    WHERE ChangeType IN ('Grant','Reserve','Consume','Release');
CREATE INDEX IX_Credit_Balance ON dbo.CreditHistory(MembershipId, CreditType, CreatedAt);

-- A plan document has stable item ids and append-only result records inside ExercisesAndResultsJson.
CREATE TABLE dbo.WorkoutPlans (
    WorkoutPlanId uniqueidentifier NOT NULL CONSTRAINT DF_Workout_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_WorkoutPlans PRIMARY KEY,
    MemberId uniqueidentifier NOT NULL,
    CoachId uniqueidentifier NOT NULL,
    Name nvarchar(150) NOT NULL,
    Goal nvarchar(500) NULL,
    StartDate date NOT NULL,
    EndDate date NULL,
    Status varchar(10) NOT NULL CONSTRAINT DF_Workout_Status DEFAULT 'Draft',
    ExercisesAndResultsJson nvarchar(max) NOT NULL,
    VisibleToMember bit NOT NULL CONSTRAINT DF_Workout_Shared DEFAULT 0,
    Notes nvarchar(2000) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Workout_CreatedAt DEFAULT SYSUTCDATETIME(),
    CreatedBy nvarchar(450) NULL,
    UpdatedAt datetime2(3) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Workout_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Workout_Coach FOREIGN KEY (CoachId) REFERENCES dbo.Employees(EmployeeId),
    CONSTRAINT CK_Workout_Dates CHECK (EndDate IS NULL OR EndDate >= StartDate),
    CONSTRAINT CK_Workout_Status CHECK (Status IN ('Draft','Active','Completed','Archived')),
    CONSTRAINT CK_Workout_Json CHECK (ISJSON(ExercisesAndResultsJson) = 1)
);
CREATE INDEX IX_Workout_Member ON dbo.WorkoutPlans(MemberId, Status, StartDate);
CREATE INDEX IX_Workout_Coach ON dbo.WorkoutPlans(CoachId, Status);

-- Notification, support ticket and reply share one typed communication table.
CREATE TABLE dbo.Messages (
    MessageId uniqueidentifier NOT NULL CONSTRAINT DF_Communication_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_Communications PRIMARY KEY,
    MessageType varchar(14) NOT NULL,
    ParentMessageId uniqueidentifier NULL,
    MemberId uniqueidentifier NULL,
    SenderUserId nvarchar(450) NULL,
    RecipientUserId nvarchar(450) NULL,
    AssignedToUserId nvarchar(450) NULL,
    Code nvarchar(30) NULL,
    Category nvarchar(50) NULL,
    Subject nvarchar(200) NULL,
    Body nvarchar(max) NOT NULL,
    Status varchar(10) NULL,
    RelatedType varchar(40) NULL,
    RelatedId uniqueidentifier NULL,
    IsRead bit NOT NULL CONSTRAINT DF_Communication_Read DEFAULT 0,
    ReadAt datetime2(3) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Communication_At DEFAULT SYSUTCDATETIME(),
    ResolvedAt datetime2(3) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Communication_Parent FOREIGN KEY (ParentMessageId) REFERENCES dbo.Messages(MessageId),
    CONSTRAINT FK_Communication_Member FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Communication_Sender FOREIGN KEY (SenderUserId) REFERENCES dbo.Users(Id),
    CONSTRAINT FK_Communication_Recipient FOREIGN KEY (RecipientUserId) REFERENCES dbo.Users(Id),
    CONSTRAINT FK_Communication_Assignee FOREIGN KEY (AssignedToUserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Communication_Type CHECK (MessageType IN ('Notification','SupportRequest','SupportReply')),
    CONSTRAINT CK_Communication_Status CHECK (Status IS NULL OR Status IN ('Open','InProgress','Resolved','Closed')),
    CONSTRAINT CK_Communication_Request CHECK (MessageType <> 'SupportRequest' OR (MemberId IS NOT NULL AND Code IS NOT NULL AND Subject IS NOT NULL AND Status IS NOT NULL)),
    CONSTRAINT CK_Communication_Reply CHECK (MessageType <> 'SupportReply' OR (ParentMessageId IS NOT NULL AND SenderUserId IS NOT NULL)),
    CONSTRAINT CK_Communication_Notification CHECK (MessageType <> 'Notification' OR RecipientUserId IS NOT NULL)
);
CREATE UNIQUE INDEX UX_Communication_Code ON dbo.Messages(Code) WHERE Code IS NOT NULL;
CREATE INDEX IX_Communication_Recipient ON dbo.Messages(RecipientUserId, IsRead, CreatedAt DESC);
CREATE INDEX IX_Communication_Thread ON dbo.Messages(ParentMessageId, CreatedAt);
CREATE INDEX IX_Communication_Support ON dbo.Messages(MessageType, Status, CreatedAt DESC);

CREATE TABLE dbo.ChangeHistory (
    ChangeId uniqueidentifier NOT NULL CONSTRAINT DF_Audit_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_AuditLogs PRIMARY KEY,
    UserId nvarchar(450) NULL,
    Action nvarchar(100) NOT NULL,
    RecordType nvarchar(50) NOT NULL,
    RecordId uniqueidentifier NULL,
    BeforeJson nvarchar(max) NULL,
    AfterJson nvarchar(max) NULL,
    Reason nvarchar(500) NULL,
    IpAddress varchar(45) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Audit_At DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_Audit_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Audit_OldJson CHECK (BeforeJson IS NULL OR ISJSON(BeforeJson) = 1),
    CONSTRAINT CK_Audit_NewJson CHECK (AfterJson IS NULL OR ISJSON(AfterJson) = 1)
);
CREATE INDEX IX_Audit_Entity ON dbo.ChangeHistory(RecordType, RecordId, CreatedAt DESC);
CREATE INDEX IX_Audit_User ON dbo.ChangeHistory(UserId, CreatedAt DESC);

CREATE TABLE dbo.RequestKeys (
    RequestId uniqueidentifier NOT NULL CONSTRAINT DF_Idempotency_Id DEFAULT NEWSEQUENTIALID() CONSTRAINT PK_IdempotencyRecords PRIMARY KEY,
    UserId nvarchar(450) NOT NULL,
    ApiPath nvarchar(200) NOT NULL,
    RequestKey nvarchar(100) NOT NULL,
    RequestHash char(64) NOT NULL,
    Status varchar(10) NOT NULL CONSTRAINT DF_Idempotency_Status DEFAULT 'Processing',
    ResultCode int NULL,
    ResultJson nvarchar(max) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Idempotency_At DEFAULT SYSUTCDATETIME(),
    ExpiresAt datetime2(3) NOT NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Idempotency_User FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Idempotency_Status CHECK (Status IN ('Processing','Completed','Failed')),
    CONSTRAINT CK_Idempotency_Expiry CHECK (ExpiresAt > CreatedAt),
    CONSTRAINT CK_Idempotency_Response CHECK (ResultJson IS NULL OR ISJSON(ResultJson) = 1)
);
CREATE UNIQUE INDEX UX_Idempotency_Request ON dbo.RequestKeys(UserId, ApiPath, RequestKey);
CREATE INDEX IX_Idempotency_Expiry ON dbo.RequestKeys(ExpiresAt);

CREATE TABLE dbo.Settings (
    Name nvarchar(100) NOT NULL CONSTRAINT PK_SystemSettings PRIMARY KEY,
    ValueJson nvarchar(max) NOT NULL,
    UpdatedAt datetime2(3) NOT NULL CONSTRAINT DF_Settings_At DEFAULT SYSUTCDATETIME(),
    UpdatedBy nvarchar(450) NULL,
    Version rowversion NOT NULL,
    CONSTRAINT FK_Settings_User FOREIGN KEY (UpdatedBy) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Settings_Json CHECK (ISJSON(ValueJson) = 1)
);

-- Stable role IDs. No user is seeded because passwords must be hashed by ASP.NET Core Identity.
INSERT dbo.Roles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES
(N'5d887f1b-4f24-44af-8e4e-893104ce0001', N'CenterManager', N'CENTERMANAGER', CONVERT(nvarchar(36), NEWID())),
(N'5d887f1b-4f24-44af-8e4e-893104ce0002', N'Coach', N'COACH', CONVERT(nvarchar(36), NEWID())),
(N'5d887f1b-4f24-44af-8e4e-893104ce0003', N'Member', N'MEMBER', CONVERT(nvarchar(36), NEWID())),
(N'5d887f1b-4f24-44af-8e4e-893104ce0004', N'Receptionist', N'RECEPTIONIST', CONVERT(nvarchar(36), NEWID()));

INSERT dbo.Settings (Name, ValueJson) VALUES
(N'bookingPolicy', N'{"classCancelBeforeHours":12,"ptCancelBeforeHours":24,"waitlistEnabled":false,"ptAutoConfirm":true}'),
(N'membershipPolicy', N'{"maxConcurrentEffectiveMemberships":1,"maxPauses":1,"maxPauseDays":30,"extendEndDateOnPause":true}'),
(N'paymentPolicy', N'{"methods":["Cash"],"refundEnabled":false,"currency":"VND"}');

-- Foreign-key indexes expected by EF Core's relational model.
CREATE INDEX IX_Attendances_RecordedBy ON dbo.Attendances(RecordedBy);
CREATE INDEX IX_Bookings_CancelledBy ON dbo.Bookings(CancelledBy);
CREATE INDEX IX_Bookings_MembershipId ON dbo.Bookings(MembershipId);
CREATE INDEX IX_ClassCoaches_AssignedBy ON dbo.ClassCoaches(AssignedBy);
CREATE INDEX IX_CreditHistory_MemberId ON dbo.CreditHistory(MemberId);
CREATE INDEX IX_Memberships_PauseApprovedBy ON dbo.Memberships(PauseApprovedBy);
CREATE INDEX IX_Memberships_PlanId ON dbo.Memberships(PlanId);
CREATE INDEX IX_Memberships_RenewedFromId ON dbo.Memberships(RenewedFromId);
CREATE INDEX IX_Messages_AssignedToUserId ON dbo.Messages(AssignedToUserId);
CREATE INDEX IX_Messages_MemberId ON dbo.Messages(MemberId);
CREATE INDEX IX_Messages_SenderUserId ON dbo.Messages(SenderUserId);
CREATE INDEX IX_Orders_PlanId ON dbo.Orders(PlanId);
CREATE INDEX IX_PTSessions_CancelledBy ON dbo.PTSessions(CancelledBy);
CREATE INDEX IX_PTSessions_MembershipId ON dbo.PTSessions(MembershipId);
CREATE INDEX IX_Payments_MemberId ON dbo.Payments(MemberId);
CREATE INDEX IX_Payments_ReceivedBy ON dbo.Payments(ReceivedBy);
CREATE INDEX IX_Settings_UpdatedBy ON dbo.Settings(UpdatedBy);

COMMIT TRANSACTION;
GO
SELECT COUNT(*) AS TableCount FROM sys.tables WHERE is_ms_shipped = 0;
SELECT name AS TableName FROM sys.tables WHERE is_ms_shipped = 0 ORDER BY name;
GO
/* ---------------------------------------------------------------------------
   dbo.WorkoutResults
   ---------------------------------------------------------------------------
   The domain model and EF configuration always expected this table, but the
   deployed development database was created without it, so every workout-result
   call failed with "Invalid object name 'dbo.WorkoutResults'".

   Run this once against any database created from the manual schema:
       sqlcmd -S . -d SportsCenterManagement -E -i database/WorkoutResults.sql

   The script is idempotent: it does nothing when the table already exists.
--------------------------------------------------------------------------- */
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.WorkoutResults', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkoutResults
    (
        WorkoutResultId       uniqueidentifier  NOT NULL
            CONSTRAINT PK_WorkoutResults PRIMARY KEY
            CONSTRAINT DF_WorkoutResults_Id DEFAULT NEWSEQUENTIALID(),
        MemberId              uniqueidentifier  NOT NULL,
        WorkoutPlanId         uniqueidentifier  NULL,
        WorkoutPlanItemId     uniqueidentifier  NULL,
        PTSessionId           uniqueidentifier  NULL,
        PerformedAt           datetime2(3)      NOT NULL,
        Status                varchar(20)       NULL,
        ActualSets            int               NULL,
        ActualRepetitions     int               NULL,
        ActualWeight          decimal(18,2)     NULL,
        ActualDurationSeconds int               NULL,
        Rating                int               NULL,
        Notes                 nvarchar(2000)    NULL,
        CreatedAt             datetime2(3)      NOT NULL
            CONSTRAINT DF_WorkoutResults_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             nvarchar(450)     NULL,
        [Version]             rowversion        NOT NULL,

        CONSTRAINT FK_WorkoutResult_Member
            FOREIGN KEY (MemberId) REFERENCES dbo.Members (MemberId),
        CONSTRAINT FK_WorkoutResult_WorkoutPlan
            FOREIGN KEY (WorkoutPlanId) REFERENCES dbo.WorkoutPlans (WorkoutPlanId)
    );

    CREATE INDEX IX_WorkoutResults_MemberId ON dbo.WorkoutResults (MemberId);
    CREATE INDEX IX_WorkoutResults_WorkoutPlanId ON dbo.WorkoutResults (WorkoutPlanId);
END
GO
-- Additive migration: never deletes existing notification history.
-- Resolve any pre-existing duplicates explicitly before applying this index.
SET XACT_ABORT ON;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Messages') AND name='UX_Notification_Event')
BEGIN
    IF EXISTS (
        SELECT RecipientUserId, Category, RelatedType, RelatedId FROM dbo.Messages
        WHERE MessageType='Notification' AND RelatedId IS NOT NULL
        GROUP BY RecipientUserId, Category, RelatedType, RelatedId HAVING COUNT(*)>1
    ) THROW 51001, 'Duplicate notification events require audited reconciliation before migration.', 1;
    CREATE UNIQUE INDEX UX_Notification_Event
        ON dbo.Messages(RecipientUserId, Category, RelatedType, RelatedId)
        WHERE MessageType='Notification' AND RelatedId IS NOT NULL;
END;


GO

-- Run against the existing SportsCenterManagement database to add training rooms.
IF OBJECT_ID(N'dbo.Rooms', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Rooms (
        RoomId uniqueidentifier NOT NULL CONSTRAINT DF_Rooms_RoomId DEFAULT NEWSEQUENTIALID(),
        Code nvarchar(30) NOT NULL,
        Name nvarchar(150) NOT NULL,
        Capacity int NOT NULL,
        Description nvarchar(2000) NULL,
        IsActive bit NOT NULL CONSTRAINT DF_Rooms_IsActive DEFAULT 1,
        CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Rooms_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_Rooms PRIMARY KEY (RoomId),
        CONSTRAINT CK_Rooms_Capacity CHECK (Capacity > 0)
    );

    CREATE UNIQUE INDEX UX_Rooms_Code ON dbo.Rooms (Code);
END
GO

IF OBJECT_ID(N'dbo.ClassSessions', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.ClassSessions', N'RoomId') IS NULL
BEGIN
    ALTER TABLE dbo.ClassSessions ADD RoomId uniqueidentifier NULL;
    ALTER TABLE dbo.ClassSessions ADD CONSTRAINT FK_Sessions_Room FOREIGN KEY (RoomId) REFERENCES dbo.Rooms (RoomId);
    CREATE INDEX IX_Sessions_Room ON dbo.ClassSessions (RoomId, StartAt, EndAt);
END
GO
-- Additive SQL-only upgrade for the current database. Use this OR EF migration, not both.
-- Does not mark EF migrations as applied. Backup/review before applying to business databases.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Payments', N'Provider') IS NULL
BEGIN
EXEC(N'ALTER TABLE [dbo].[Payments] DROP CONSTRAINT [CK_Payments_Method];

ALTER TABLE [dbo].[Payments] DROP CONSTRAINT [CK_Payments_PaidAt];

DROP INDEX [IX_Payments_Revenue] ON [dbo].[Payments];
DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N''[dbo].[Payments]'') AND [c].[name] = N''Method'');
IF @var IS NOT NULL EXEC(N''ALTER TABLE [dbo].[Payments] DROP CONSTRAINT '' + @var + '';'');
ALTER TABLE [dbo].[Payments] ALTER COLUMN [Method] varchar(20) NOT NULL;
ALTER TABLE [dbo].[Payments] ADD DEFAULT ''Cash'' FOR [Method];
CREATE INDEX [IX_Payments_Revenue] ON [dbo].[Payments] ([Status], [PaidAt]) INCLUDE ([Amount], [Method]);

ALTER TABLE [dbo].[Payments] ADD [AccountHolder] nvarchar(150) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankAccountNumber] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankCode] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [BankSubAccount] nvarchar(50) NULL;

ALTER TABLE [dbo].[Payments] ADD [ExpiresAt] datetime2(3) NULL;

ALTER TABLE [dbo].[Payments] ADD [FulfillmentSnapshotJson] nvarchar(max) NULL;

ALTER TABLE [dbo].[Payments] ADD [IsTest] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [dbo].[Payments] ADD [Provider] varchar(20) NULL;

ALTER TABLE [dbo].[Payments] ADD [ProviderTransactionId] bigint NULL;

ALTER TABLE [dbo].[Payments] ADD [TransferReference] varchar(60) NULL;

');
EXEC(N'CREATE TABLE [dbo].[SePayPaymentEvents] (
    [ProviderTransactionId] bigint NOT NULL,
    [IsTest] bit NOT NULL,
    [Gateway] nvarchar(50) NOT NULL,
    [AccountNumber] nvarchar(50) NOT NULL,
    [SubAccount] nvarchar(50) NULL,
    [TransactionAt] datetime2(3) NOT NULL,
    [ReceivedAt] datetime2(3) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Direction] nvarchar(10) NOT NULL,
    [TransferReference] nvarchar(60) NULL,
    [ReferenceCode] nvarchar(150) NULL,
    [PaymentId] uniqueidentifier NULL,
    [Disposition] nvarchar(40) NOT NULL,
    [Reason] nvarchar(300) NOT NULL,
    [PayloadDigest] char(64) NOT NULL,
    [PayloadConflictCount] int NOT NULL,
    [LastConflictAt] datetime2(3) NULL,
    [Version] rowversion NOT NULL,
    CONSTRAINT [PK_SePayPaymentEvents] PRIMARY KEY ([IsTest], [ProviderTransactionId]),
    CONSTRAINT [FK_SePayPaymentEvents_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [dbo].[Payments] ([PaymentId])
);

CREATE UNIQUE INDEX [IX_Payments_IsTest_ProviderTransactionId] ON [dbo].[Payments] ([IsTest], [ProviderTransactionId]) WHERE ProviderTransactionId IS NOT NULL;

CREATE INDEX [IX_Payments_Method_Status_ExpiresAt] ON [dbo].[Payments] ([Method], [Status], [ExpiresAt]);

CREATE UNIQUE INDEX [IX_Payments_TransferReference] ON [dbo].[Payments] ([TransferReference]) WHERE TransferReference IS NOT NULL;

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_Method] CHECK (Method IN (''Cash'',''BankTransfer''));

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_PaidAt] CHECK (Status <> ''Succeeded'' OR (PaidAt IS NOT NULL AND (Method <> ''Cash'' OR ReceivedBy IS NOT NULL)));

ALTER TABLE [dbo].[Payments] ADD CONSTRAINT [CK_Payments_Provider] CHECK ((Method = ''Cash'' AND Provider IS NULL AND TransferReference IS NULL AND ExpiresAt IS NULL AND BankCode IS NULL AND BankAccountNumber IS NULL AND BankSubAccount IS NULL AND AccountHolder IS NULL AND FulfillmentSnapshotJson IS NULL AND ProviderTransactionId IS NULL AND IsTest = 0) OR (Method = ''BankTransfer'' AND Provider IS NOT NULL AND Provider = ''SePay'' AND TransferReference IS NOT NULL AND ExpiresAt IS NOT NULL AND BankCode IS NOT NULL AND BankAccountNumber IS NOT NULL AND AccountHolder IS NOT NULL AND FulfillmentSnapshotJson IS NOT NULL AND ISJSON(FulfillmentSnapshotJson) = 1 AND ReceivedBy IS NULL AND Amount > 0 AND Amount = FLOOR(Amount) AND ExpiresAt > CreatedAt AND (Status <> ''Succeeded'' OR ProviderTransactionId IS NOT NULL)));

CREATE INDEX [IX_SePayPaymentEvents_Disposition_ReceivedAt] ON [dbo].[SePayPaymentEvents] ([Disposition], [ReceivedAt]);

CREATE INDEX [IX_SePayPaymentEvents_PaymentId] ON [dbo].[SePayPaymentEvents] ([PaymentId]);

UPDATE dbo.Settings SET ValueJson = JSON_MODIFY(ValueJson, ''$.methods'', JSON_QUERY(''["Cash","BankTransfer"]'')) WHERE Name = ''paymentPolicy'';


');
END
COMMIT;
GO


-- Existing SQL-only installations. Matches AddClassRegistrationType and AddPlanPriority.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.Classes', N'RegistrationType') IS NULL
    ALTER TABLE dbo.Classes ADD RegistrationType varchar(16) NOT NULL
        CONSTRAINT DF_Classes_RegistrationType DEFAULT ('Both') WITH VALUES;
IF OBJECT_ID(N'dbo.CK_Classes_RegistrationType', N'C') IS NULL
    EXEC(N'ALTER TABLE dbo.Classes WITH CHECK ADD CONSTRAINT CK_Classes_RegistrationType
        CHECK (RegistrationType IN (''SingleSession'',''FullCourse'',''Both''))');
IF COL_LENGTH(N'dbo.Plans', N'Priority') IS NULL
    ALTER TABLE dbo.Plans ADD Priority int NOT NULL CONSTRAINT DF_Plans_Priority DEFAULT (1) WITH VALUES;
IF OBJECT_ID(N'dbo.CK_Plans_Priority', N'C') IS NULL
    EXEC(N'ALTER TABLE dbo.Plans WITH CHECK ADD CONSTRAINT CK_Plans_Priority CHECK (Priority >= 1)');
COMMIT;
GO
