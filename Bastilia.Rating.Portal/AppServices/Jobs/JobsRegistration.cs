using JoinRpg.Common.WebInfrastructure.Job;

namespace Bastilia.Rating.Portal.AppServices.Jobs;

internal static class JobsRegistration
{
    public static void AddBastiliaJobs(this IServiceCollection services)
    {
        services.AddJob<NewsReminderJob>();
        services.AddJob<RefreshUsersJob>();
        services.AddTransient<IJobImpersonator, RobotJobImpersonator>();
    }
}
