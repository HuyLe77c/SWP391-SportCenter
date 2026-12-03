"""Attach reviewed existing assertions to the exact observed TRX result, not names alone."""
from pathlib import Path
import json
import re
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'reports/spec-audit'
catalog=json.loads((OUT/'people-catalog.json').read_text(encoding='utf-8'))
for req in catalog:
    req['scenarios']=[s for s in req['scenarios'] if '-OBS-' not in s['id']]
    req['codeEvidence']=[e for e in req['codeEvidence'] if not e.get('note','').startswith('Reviewed business method')]
# Each entry was checked against source assertions and the actual business method body.
# SIDs are the DOCX XML-source identifiers, not keyword matches.
entries=[
('S00520 S00604','IdentityAuthServiceTests','LoginWithLockedAccountReturnsAccountLocked','Identity/IdentityAuthService.cs','LoginAsync','Locked account and correct password','Login fails, response null, AUTH_ACCOUNT_LOCKED','Negative Path'),
('S00521 S00605','IdentityAuthServiceTests','LoginWithDisabledAccountReturnsSafeFailure','Identity/IdentityAuthService.cs','LoginAsync','Disabled account','Login fails, response null, AUTH_ACCOUNT_DISABLED','Negative Path'),
('S00522 S00510 S00617','IdentityAuthServiceTests','LoginWhileLockedOutReturnsAccountLocked','Identity/IdentityAuthService.cs','LoginAsync','LockoutEnd in the future','No access token, AUTH_ACCOUNT_LOCKED','Negative Path'),
('S00519','IdentityAuthServiceTests','LoginWithInvalidPasswordIncrementsLockoutCounter','Identity/IdentityAuthService.cs','LoginAsync','Existing active account and incorrect password','Failure and AccessFailedCount equals one','Negative Path'),
('S00486 S00512 S00621','IdentityAuthServiceTests','LoginWithValidEmailReturnsRoleBearingAccessToken','Identity/IdentityAuthService.cs','LoginAsync','Active CenterManager with correct password','Succeeded, role collection contains CenterManager, accessToken nonempty','Happy Path'),
('S00577 S00583','IdentityAuthServiceTests','ChangePasswordWithWrongCurrentPasswordFails','Identity/IdentityAuthService.cs','ChangePasswordAsync','Active account; wrong current password','No password replacement, AUTH_INVALID_CREDENTIALS','Negative Path'),
('S00579','IdentityAuthServiceTests','ChangePasswordToTheSamePasswordIsRejected','Identity/IdentityAuthService.cs','ChangePasswordAsync','New password equals current password','Failure VALIDATION_ERROR','Validation'),
('S00585','IdentityAuthServiceTests','ChangePasswordWithValidCurrentPasswordSucceeds','Identity/IdentityAuthService.cs','ChangePasswordAsync','Correct current password and different strong new password','Identity CheckPasswordAsync validates new password','Happy Path'),
('S00587','IdentityAuthServiceTests','SuccessfulPasswordChangeRecordsAudit','Identity/IdentityAuthService.cs','ChangePasswordAsync','Successful password change by owner','ChangeHistory action ChangePassword, user/IP correct, no before/after secrets','Database'),
('S00514','IdentityAuthServiceTests','LoginStoresOnlyAHashedRefreshToken','Identity/RefreshTokenService.cs','IssueAsync','Active account logs in','Stored token key has RefreshToken prefix; raw token not present','Database'),
('S00562 S00570','IdentityAuthServiceTests','RefreshRotatesAndRejectsThePreviousToken','Identity/RefreshTokenService.cs','RotateAsync','Valid issued refresh token used then replayed','New token differs; replay fails AUTH_REFRESH_INVALID','State Transition'),
('S00567','IdentityAuthServiceTests','RefreshWithUnknownTokenFails','Identity/RefreshTokenService.cs','RotateAsync','Unknown raw refresh token','Failure AUTH_REFRESH_INVALID','Negative Path'),
('S00552','IdentityAuthServiceTests','LogoutRevokesTheCallersRefreshToken','Identity/RefreshTokenService.cs','RevokeAsync','Caller owns raw refresh token','Refresh after logout fails','State Transition'),
('S00586','IdentityAuthServiceTests','PasswordChangeRevokesAllRefreshTokens','Identity/IdentityAuthService.cs','ChangePasswordAsync','Authenticated password change after login','Old refresh fails and UserTokens count zero','Cross-module'),
('S00561 S00571','IdentityAuthServiceTests','RefreshForDisabledAccountRevokesTheTokenChain','Identity/IdentityAuthService.cs','RefreshAsync','Account becomes Disabled after issuing token','Refresh fails and UserTokens count zero','Cross-module'),
('S00593','IdentityAuthServiceTests','ForgotPasswordSendsAResetLinkOnlyForActiveAccounts','Identity/IdentityAuthService.cs','ForgotPasswordAsync','Forgot-password requests to active and disabled accounts','One email to active address containing reset token link','Happy Path'),
('S00594 S00597 S00629','IdentityAuthServiceTests','ResetPasswordConsumesTheTokenAndRevokesSessions','Identity/IdentityAuthService.cs','ResetPasswordAsync','Valid email reset token, first reset then replay','First succeeds, replay AUTH_RESET_TOKEN_INVALID, old refresh fails, password check succeeds','State Transition'),
('S00637 S00666 S00691','MemberServiceTests','CreateGeneratesNumberAndWritesAudit','Members/MemberService.cs','CreateAsync','Manager creates valid profile','MB- number generated, Active status, creation timestamp and CreateMember audit','Happy Path'),
('S00664','MemberServiceTests','CreateNormalizesPhoneAndEmail','Members/MemberService.cs','CreateAsync','Phone +84 90-123-4567; email padded mixed case','Phone 0901234567, email member@example.com','Validation'),
('S00676 S00765','MemberServiceTests','CreateRejectsDuplicatePhoneNumber','Members/MemberService.cs','CreateAsync','Existing canonical phone; retry with spaced representation','MEMBER_ALREADY_EXISTS','Negative Path'),
('S00677','MemberServiceTests','CreateRejectsUnknownUserId','Members/MemberService.cs','CreateAsync','Nonexistent user GUID','VALIDATION_ERROR','Negative Path'),
('S00668 S00678','MemberServiceTests','CreateRejectsAccountAlreadyLinkedToAnotherMember','Members/MemberService.cs','CreateAsync','User already bound to first member; create second','MEMBER_ALREADY_EXISTS','Negative Path'),
('S00640','MemberServiceTests','CreateRejectsFutureDateOfBirth','Members/MemberService.cs','CreateAsync','Tomorrow DOB','VALIDATION_ERROR','Boundary'),
('S00706 S00702','MemberServiceTests','SearchPaginatesAndFiltersByStatus','Members/MemberService.cs','SearchAsync','Three profiles, one blocked; page size two','TotalCount three, two page items, two pages; blocked filter only matching ID','Happy Path'),
('S00711 S00766','MemberServiceTests','MemberOnlyReadsOwnProfile','Members/MemberService.cs','GetAsync','Owner and stranger read same member','Owner succeeds; stranger AUTH_FORBIDDEN','Authorization'),
('S00731','MemberServiceTests','OwnerCanOnlyUpdateAddress','Members/MemberService.cs','UpdateAsync','Owner updates address then FullName','Address saved; name modification denied','Authorization'),
('S00722 S00723','MemberServiceTests','ReceptionistUpdatesProfileButNotNotes','Members/MemberService.cs','UpdateAsync','Receptionist updates permitted name/address then Notes','Name/address change, UpdatedAt populated, Notes denied, UpdateMember audit exists','Authorization'),
('S00720','MemberServiceTests','UpdateRejectsPhoneUsedByAnotherMember','Members/MemberService.cs','UpdateAsync','Phone belongs to different member','MEMBER_ALREADY_EXISTS','Negative Path'),
('S00750','MemberServiceTests','BlockAndActivateChangeStatusWithAudit','Members/MemberService.cs','BlockAsync','Manager blocks with reason then reactivates','Blocked then Active; audit actions/reason preserved','State Transition'),
('S00811 S00812 S00813','EmployeeServiceTests','CreateWithNewAccountAssignsRoleWritesAuditAndQueuesEmail','Employees/EmployeeService.cs','CreateAsync','Manager creates Coach with specialization Powerlifting','EMP number; IsCoach; specialization; one setup email; user Coach role; CreateEmployee audit','Cross-module'),
('S00816','EmployeeServiceTests','CreateRejectsEmailOwnedByAnotherAccount','Employees/EmployeeService.cs','CreateAsync','Email belongs to another login without explicit linking','EMPLOYEE_ALREADY_EXISTS failure, no success','Negative Path'),
('S00808','EmployeeServiceTests','CreateRejectsDuplicatePhoneNumber','Employees/EmployeeService.cs','CreateAsync','Duplicate employee phone','EMPLOYEE_ALREADY_EXISTS','Negative Path'),
('S00809','EmployeeServiceTests','CreateLinksAnExistingAccountWithoutCreatingAnother','Employees/EmployeeService.cs','CreateAsync','Manager supplies explicit existing UserId and matching email','Same UserId linked; user count one; no new-account email','Happy Path'),
('S00829 S00825','EmployeeServiceTests','UpdateRefreshesCoachProfileAndAccountEmail','Employees/EmployeeService.cs','UpdateAsync','Change Coach email, specialization, public profile','User email synchronized, same user ID, specialization/public fields correct','Cross-module'),
('S00835 S00836 S00838 S00868','EmployeeServiceTests','TerminateReportsFutureAssignmentsAndKeepsHistory','Employees/EmployeeService.cs','TerminateAsync','Coach with one future class and PT; terminate','Both future assignments returned, terminated persisted, class/PT records retained','Cross-module'),
('S00953 S01053','MembershipServiceTests','PurchaseRejectsInactivePlan','Memberships/MembershipService.cs','PurchaseAsync','Inactive plan selected','PLAN_INACTIVE failure','Negative Path'),
('S00945','MembershipServiceTests','PurchaseRejectsBlockedMember','Memberships/MembershipService.cs','PurchaseAsync','Member Blocked','MEMBER_INACTIVE failure','Negative Path'),
('S00901 S01054','MembershipServiceTests','PlanPriceChangeKeepsPurchasedSnapshot','Memberships/MembershipService.cs','PurchaseAsync','Purchase at 100000, update plan price to 250000/name','Purchased price remains100000, plan name snapshot retained','Cross-module'),
('S00979 S00990 S01056','MembershipServiceTests','RenewWhileActiveSchedulesTheNextTerm','Memberships/MembershipService.cs','RenewAsync','Renew active term','Scheduled new term starts exactly old EndAt; renewedFromId references original; old history preserved','State Transition'),
('S00980','MembershipServiceTests','RenewAnExpiredMembershipStartsNow','Memberships/MembershipService.cs','RenewAsync','Renew expired term','New Active term start lies within operation time window','Boundary'),
('S01012 S01014','MembershipServiceTests','PauseSuspendsTheMembershipAndBlocksEntitlement','Memberships/MembershipService.cs','PauseAsync','Active GymAccess paused','Suspended, PauseStart correct, entitlement denied','Cross-module'),
('S01038 S01039 S01059','MembershipServiceTests','CancelKeepsThePaymentAndStoresTheReason','Memberships/MembershipService.cs','CancelAsync','Valid manager cancellation with reason Member relocated','Cancelled with reason/timestamp; Payment still exists','State Transition'),
('S01040','MembershipServiceTests','CancelRejectsAnExpiredMembership','Memberships/MembershipService.cs','CancelAsync','Expired term cancellation','VALIDATION_ERROR; not resurrected','Negative Path'),
('S01022 S01028','MembershipServiceTests','ExpireDueOnlyMarksDueActiveMembershipsOnce','Memberships/MembershipService.cs','ExpireDueAsync','Due Active and future Active; run expiry twice','First run changes one, repeat changes zero; future remains Active','State Transition'),
]

results={}
for path in sorted((OUT/'executions').glob('*.trx')):
    tree=ET.parse(path); ns={'t':tree.getroot().tag.split('}')[0][1:]}
    for item in tree.findall('.//t:UnitTestResult',ns):
        results.setdefault(item.attrib['testName'],[]).append((path,item.attrib))

for sids,cls,method,code,symbol,given,oracle,category in entries:
    source=ROOT/'src/SportsCenterManagement.Infrastructure'/code
    lines=source.read_text(encoding='utf-8-sig').splitlines()
    line=next((i for i,l in enumerate(lines,1) if f' {symbol}(' in l),1)
    testpath=ROOT/'tests/SportsCenterManagement.Tests'/f'{cls}.cs'
    testtext=testpath.read_text(encoding='utf-8-sig')
    fullname=f'SportsCenterManagement.Tests.{cls}.{method}'
    observed=results.get(fullname,[])
    chosen=observed[-1] if observed else None
    for req in catalog:
        if not set(sids.split()).intersection(req['sourceIds']):continue
        req['codeEvidence'].append(dict(path=source.relative_to(ROOT).as_posix(),line=line,symbol=symbol,note='Reviewed business method and matching assertions; observed scenario only, not whole requirement proof.'))
        sc=dict(id=f'{req["id"]}-OBS-{len(req["scenarios"])+1:02}',category=category,given=given,
                when=f'Execute {fullname}',expected=oracle,oracle=oracle,testMethod=fullname,
                executionStatus='NOT TESTED',evidence=[f'{testpath.relative_to(ROOT).as_posix()}: {method} assertions reviewed'])
        if chosen:
            p,result=chosen
            sc.update(executionStatus='PASS' if result['outcome']=='Passed' else 'FAIL',
                      actualResult=f'{result["outcome"]}; test assertions executed; duration {result.get("duration")}',
                      evidence=sc['evidence']+[f'{p.relative_to(ROOT).as_posix()} executionId={result["executionId"]}'])
        req['scenarios'].append(sc)
        req['notes']+=' One concrete observed scenario added; other paths still require execution/design review.'

(OUT/'people-catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Attached {len(entries)} manually reviewed requirement/assertion mappings; no whole-requirement PASS promotion.')
