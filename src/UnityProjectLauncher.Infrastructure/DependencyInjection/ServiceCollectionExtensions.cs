using Microsoft.Extensions.DependencyInjection;
using UnityProjectLauncher.Core.Abstractions;
using UnityProjectLauncher.Infrastructure.FileSystem;
using UnityProjectLauncher.Infrastructure.Git;
using UnityProjectLauncher.Infrastructure.Process;
using UnityProjectLauncher.Infrastructure.Projects;
using UnityProjectLauncher.Infrastructure.Services;
using UnityProjectLauncher.Infrastructure.Unity;
using UnityProjectLauncher.Infrastructure.Workflows;

namespace UnityProjectLauncher.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IFileSystem, PhysicalFileSystem>();
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IProjectHistoryService, ProjectHistoryService>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IUriLauncher, SystemUriLauncher>();

        services.AddSingleton<UnityHubDiscovery>();
        services.AddSingleton<UnityCommonPathDiscovery>();
        services.AddSingleton<UnityEditorValidator>();
        services.AddSingleton<IUnityInstallationService, UnityInstallationService>();

        services.AddSingleton<UnityTemplateDiscovery>();
        services.AddSingleton<FolderStructureGenerator>();
        services.AddSingleton<IUnityProjectService, UnityProjectService>();
        services.AddSingleton<IProjectDetectionService, ProjectDetectionService>();

        services.AddSingleton<IGitService, GitService>();
        services.AddSingleton<IGitHubService, GitHubService>();
        services.AddSingleton<IGitHubSetupService, GitHubSetupService>();
        services.AddSingleton<IGitHubAuthenticationService, GitHubAuthenticationService>();
        services.AddSingleton<IGitHubRepositoryService, GitHubRepositoryService>();
        services.AddSingleton<IGitHubTemplateService, GitHubTemplateService>();
        services.AddSingleton<IRepositoryCloneService, RepositoryCloneService>();
        services.AddSingleton<IProjectWorkflowService, GitHubProjectWorkflowService>();

        return services;
    }
}
