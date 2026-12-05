using System;
using System.Linq;
using System.Threading.Tasks;
using Guts.Application.Repositories;
using Guts.Domain.LoginSessionAggregate;

namespace Guts.Application.Services;

internal class LoginSessionService(
    ILoginSesssionRepository loginSesssionRepository,
    bool enforceClientIpMatch = false) : ILoginSessionService
{
    public async Task<LoginSession> GetSessionAsync(string publicIdentifier, string clientIpAddress, string sessionToken = null)
    {
        string ipFilter = enforceClientIpMatch ? clientIpAddress : null;
        var session = await loginSesssionRepository.GetSingleAsync(publicIdentifier, ipFilter, sessionToken);
        if (session.IsExpired(DateTime.UtcNow))
        {
            await loginSesssionRepository.DeleteAsync(session);
            throw new DataNotFoundException();
        }

        if (!string.IsNullOrEmpty(session.LoginToken))
        {
            await loginSesssionRepository.DeleteAsync(session);
        }

        return session;
    }

    public async Task<LoginSession> CreateSessionAsync(string clientIpAddress)
    {
        var newSession = LoginSession.Create(clientIpAddress);
        return await loginSesssionRepository.AddAsync(newSession);
    }

    public async Task CleanUpOldSessionsAsync()
    {
        var allSessions = await loginSesssionRepository.GetAllAsync();
        DateTime now = DateTime.UtcNow;
        var sessionsToDelete = allSessions.Where(s => s.IsExpired(now)).ToList();
        await loginSesssionRepository.DeleteBulkAsync(sessionsToDelete);
    }

    public async Task CancelSessionAsync(string publicIdentifier, string clientIpAddress)
    {
        string ipFilter = enforceClientIpMatch ? clientIpAddress : null;
        var session = await loginSesssionRepository.GetSingleAsync(publicIdentifier, ipFilter);
        session.Cancel();
        await loginSesssionRepository.UpdateAsync(session);
    }

    public async Task SetLoginTokenForSessionAsync(string publicIdentifier, string clientIpAddress, string loginToken)
    {
        string ipFilter = enforceClientIpMatch ? clientIpAddress : null;
        var session = await loginSesssionRepository.GetSingleAsync(publicIdentifier, ipFilter);
        session.AttachLoginToken(loginToken, clientIpAddress, enforceClientIpMatch);
        await loginSesssionRepository.UpdateAsync(session);
    }
}