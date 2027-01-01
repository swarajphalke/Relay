using Relay.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Relay.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<IAttachmentService, AttachmentService>();
        services.AddScoped<ISlaPolicyService, SlaPolicyService>();
        services.AddScoped<ITeamService, TeamService>();
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
