using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;

namespace SportsCenterManagement.Application.Interfaces;

public interface IMemberProfileChangeService
{
    Task<OperationResult> RequestAsync(string userId,RequestProfileChange request,CancellationToken cancellationToken=default);
    Task<OperationResult> ConfirmAsync(string userId,string code,CancellationToken cancellationToken=default);
}
