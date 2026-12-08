using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Members;

public sealed class MemberProfileChangeService(SportsCenterDbContext db,UserManager<ApplicationUser> users,IEmailSender emails) : IMemberProfileChangeService
{
    private static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web);
    private const string InvalidCode="PROFILE_CHANGE_CODE_INVALID";
    private sealed class PendingChange
    {
        public Guid MemberId{get;set;}
        public string VerifiedEmail{get;set;}="";
        public RequestProfileChange Changes{get;set;}=new();
        public string Nonce{get;set;}="";
        public string CodeHash{get;set;}="";
        public DateTime ExpiresAt{get;set;}
        public int Attempts{get;set;}
    }
    public async Task<OperationResult> RequestAsync(string userId,RequestProfileChange request,CancellationToken cancellationToken=default)
    {
        var user=await users.FindByIdAsync(userId);
        if(user is null||user.AccountStatus!="Active"||!user.EmailConfirmed||string.IsNullOrWhiteSpace(user.Email))
            return OperationResult.Failure(MemberErrorCodes.Forbidden,"A verified active account is required.");
        string code;
        await using(var mutation=await SchedulingMutationLock.AcquireAsync(db,cancellationToken))
        {
            var member=await db.Members.SingleOrDefaultAsync(x=>x.UserId==userId,cancellationToken);
            if(member is null||member.Status!="Active")return OperationResult.Failure(MemberErrorCodes.Forbidden,"An active own member profile is required.");
            var validation=await ValidateChangesAsync(member.MemberId,userId,request,cancellationToken);
            if(validation is not null)return validation;
            code=RandomNumberGenerator.GetInt32(0,1000000).ToString("D6",CultureInfo.InvariantCulture);
            var nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var pending=new PendingChange{MemberId=member.MemberId,VerifiedEmail=user.Email,Changes=request,Nonce=nonce,CodeHash=Hash(userId,nonce,code),ExpiresAt=DateTime.UtcNow.AddMinutes(10)};
            var name=SettingName(userId);var setting=await db.Settings.SingleOrDefaultAsync(x=>x.Name==name,cancellationToken);
            if(setting is null){setting=new Setting{Name=name};db.Settings.Add(setting);}
            setting.ValueJson=JsonSerializer.Serialize(pending,JsonOptions);setting.UpdatedAt=DateTime.UtcNow;setting.UpdatedBy=userId;
            await db.SaveChangesAsync(cancellationToken);
        }
        // Email transport is outside the SQL scheduling lock/transaction.
        await emails.SendAsync(user.Email,"Verify your member profile change",$"Code: {code}\nThis code expires in 10 minutes and can be used once. Ignore it if you did not request this change.",cancellationToken);
        return OperationResult.Success();
    }
    public async Task<OperationResult> ConfirmAsync(string userId,string code,CancellationToken cancellationToken=default)
    {
        await using var mutation=await SchedulingMutationLock.AcquireAsync(db,cancellationToken);
        var user=await users.FindByIdAsync(userId);var name=SettingName(userId);
        var setting=await db.Settings.SingleOrDefaultAsync(x=>x.Name==name,cancellationToken);
        if(setting is null)return Rejected();
        PendingChange? pending;
        try{pending=JsonSerializer.Deserialize<PendingChange>(setting.ValueJson,JsonOptions);}catch(JsonException){return Rejected();}
        if(pending is null||pending.ExpiresAt<=DateTime.UtcNow||pending.Attempts>=5||user is null||user.AccountStatus!="Active"||!user.EmailConfirmed
            ||!string.Equals(user.Email,pending.VerifiedEmail,StringComparison.OrdinalIgnoreCase))
        {
            db.Settings.Remove(setting);await db.SaveChangesAsync(cancellationToken);return Rejected();
        }
        if(!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(pending.CodeHash),Encoding.UTF8.GetBytes(Hash(userId,pending.Nonce,code))))
        {
            pending.Attempts++;
            if(pending.Attempts>=5)db.Settings.Remove(setting);else setting.ValueJson=JsonSerializer.Serialize(pending,JsonOptions);
            await db.SaveChangesAsync(cancellationToken);return Rejected();
        }
        var member=await db.Members.SingleOrDefaultAsync(x=>x.MemberId==pending.MemberId&&x.UserId==userId,cancellationToken);
        if(member is null||member.Status!="Active")return Rejected();
        var validation=await ValidateChangesAsync(member.MemberId,userId,pending.Changes,cancellationToken);if(validation is not null)return validation;
        var before=JsonSerializer.Serialize(new{member.FullName,member.DateOfBirth,member.Email,member.PhoneNumber});
        var changes=pending.Changes;
        if(changes.FullName is not null)member.FullName=changes.FullName.Trim();
        if(changes.DateOfBirth is not null)member.DateOfBirth=changes.DateOfBirth;
        if(changes.Email is not null)member.Email=changes.Email.Trim().ToLowerInvariant();
        if(changes.PhoneNumber is not null)member.PhoneNumber=NormalizePhone(changes.PhoneNumber)!;
        member.UpdatedAt=DateTime.UtcNow;member.UpdatedBy=userId;
        db.Settings.Remove(setting);
        db.ChangeHistory.Add(new ChangeRecord{ChangeId=Guid.NewGuid(),UserId=userId,Action="VerifyMemberProfileChange",RecordType="Member",RecordId=member.MemberId,
            BeforeJson=before,AfterJson=JsonSerializer.Serialize(new{member.FullName,member.DateOfBirth,member.Email,member.PhoneNumber}),Reason="Profile change authorized by single-use code sent to the verified account email.",CreatedAt=DateTime.UtcNow});
        if(changes.Email is not null)
        {
            var newEmail=member.Email!;
            user.Email=newEmail;
            user.NormalizedEmail=users.NormalizeEmail(newEmail);
            user.UserName=newEmail;
            user.NormalizedUserName=users.NormalizeName(newEmail);
            user.EmailConfirmed=true;
        }
        if(changes.PhoneNumber is not null)
        {
            user.PhoneNumber=member.PhoneNumber;
        }
        if(changes.Email is not null||changes.PhoneNumber is not null)
        {
            var userUpdate=await users.UpdateAsync(user);
            if(!userUpdate.Succeeded)
                return OperationResult.Failure(MemberErrorCodes.AlreadyExists,"Could not update the linked login account with the new email or phone number.");
        }
        try{await db.SaveChangesAsync(cancellationToken);}
        catch(DbUpdateConcurrencyException){return OperationResult.Failure(MemberErrorCodes.ConcurrencyConflict,"The profile changed. Request a new verification code.");}
        return OperationResult.Success();
    }
    private async Task<OperationResult?> ValidateChangesAsync(Guid memberId,string userId,RequestProfileChange changes,CancellationToken token)
    {
        if(changes.FullName is not null&&string.IsNullOrWhiteSpace(changes.FullName))return OperationResult.Failure(MemberErrorCodes.ValidationError,"FullName must not be blank.");
        if(changes.PhoneNumber is not null)
        {
            var phone=NormalizePhone(changes.PhoneNumber);if(phone is null)return OperationResult.Failure(MemberErrorCodes.ValidationError,"PhoneNumber is invalid.");
            if(await db.Members.AnyAsync(x=>x.MemberId!=memberId&&x.PhoneNumber==phone,token))return OperationResult.Failure(MemberErrorCodes.AlreadyExists,"PhoneNumber already belongs to a member.");
        }
        if(changes.Email is not null)
        {
            var email=changes.Email.Trim().ToUpperInvariant();
            var others=db.Members.Where(x=>x.MemberId!=memberId&&x.Email!=null);
            var duplicate=db.Database.IsSqlServer()
                ?await others.AnyAsync(x=>EF.Functions.Collate(x.Email!,"Latin1_General_100_CI_AS")==email,token)
                :await others.AnyAsync(x=>string.Equals(x.Email,email,StringComparison.OrdinalIgnoreCase),token);
            if(duplicate)return OperationResult.Failure(MemberErrorCodes.AlreadyExists,"Email already belongs to a member.");
            var existingUser=await users.FindByEmailAsync(changes.Email.Trim());
            if(existingUser is not null&&existingUser.Id!=userId)return OperationResult.Failure(MemberErrorCodes.AlreadyExists,"Email already belongs to another account.");
        }
        return null;
    }
    private static string? NormalizePhone(string phone)
    {
        var value=new string(phone.Where(char.IsAsciiDigit).ToArray());if(value.Length==11&&value.StartsWith("84",StringComparison.Ordinal))value="0"+value[2..];
        return value.Length==10&&value[0]=='0'?value:null;
    }
    private static string SettingName(string userId)=>"profile-change:"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId)));
    private static string Hash(string userId,string nonce,string code)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}:{nonce}:{code}")));
    private static OperationResult Rejected()=>OperationResult.Failure(InvalidCode,"The verification code is invalid or expired.");
}
