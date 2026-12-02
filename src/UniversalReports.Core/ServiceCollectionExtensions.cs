using Microsoft.Extensions.DependencyInjection;

namespace UniversalReports.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the engine, the built-in exporters and the report catalog.
    /// Each report still needs its <see cref="ISearchService{TSearch,TRow}"/> registered by the host.
    /// </summary>
    public static IServiceCollection AddUniversalReports(
        this IServiceCollection services,
        Action<ReportRegistry> configureReports,
        Action<ReportOptions>? configureOptions = null)
    {
        var registry = new ReportRegistry();
        configureReports(registry);

        var options = new ReportOptions();
        configureOptions?.Invoke(options);

        services.AddSingleton(registry);
        services.AddSingleton(options);
        services.AddSingleton<IReportExporter, CsvExporter>();
        services.AddSingleton<IReportExporter, HtmlExporter>();
        services.AddScoped<ReportEngine>();

        return services;
    }
}
