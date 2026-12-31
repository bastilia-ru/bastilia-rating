using System.Net;
using Bastilia.Rating.Domain;
using Bastilia.Rating.Domain.DomainServices;
using JoinRpg.Common.WebInfrastructure.Job;

namespace Bastilia.Rating.Portal.AppServices.Jobs;

/// <summary>
/// Ежедневно обновляет ник и аватарку всех пользователей рейтинга из joinrpg, не дожидаясь их входа.
/// Именно всех, а не только действующих бастильцев: joinrpg добавляет ⌗ к имени бастильца и снимает при выходе из клуба,
/// и у вышедших ник тоже должен обновиться.
/// </summary>
// Отсчёт от полуночи UTC: в полночь joinrpg сам расставляет ⌗ в именах, час — запас, чтобы забрать уже новые имена.
[JobDelay(1)]
internal sealed class RefreshUsersJob(
    IBastiliaMemberRepository memberRepository,
    UserImportService userImportService,
    ILogger<RefreshUsersJob> logger) : IJob
{
    /// <summary>
    /// Столько ошибок подряд — это уже сбой joinrpg, базы или доступа, а не беда отдельных пользователей.
    /// </summary>
    private const int MaxFailuresInRow = 5;

    public async Task RunOnce(CancellationToken cancellationToken)
    {
        // Неположительный id — псевдопользователь, в joinrpg его нет.
        var members = (await memberRepository.GetAllAsync()).Where(m => m.JoinrpgUserId.Value > 0).ToList();
        var updated = 0;
        var failed = 0;
        var failuresInRow = 0;

        foreach (var member in members)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await userImportService.RefreshUser(member, cancellationToken))
                {
                    updated++;
                }
                failuresInRow = 0;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Gone)
            {
                failuresInRow = 0;
                failed++;
                logger.LogWarning("Пользователя {UserId} больше нет в joinrpg, оставляем прежние данные", member.JoinrpgUserId);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
                logger.LogWarning(ex, "Не удалось обновить пользователя {UserId} из joinrpg, оставляем прежние данные", member.JoinrpgUserId);
                if (++failuresInRow == MaxFailuresInRow)
                {
                    throw new InvalidOperationException($"Обновление пользователей прервано: {MaxFailuresInRow} ошибок подряд", ex);
                }
            }
        }

        logger.LogInformation("Обновление пользователей из joinrpg завершено: всего {TotalCount}, изменилось {UpdatedCount}, ошибок {FailedCount}",
            members.Count, updated, failed);
    }
}
