using Documents.Application.Abstractions;
using Documents.Infrastructure.Persistence;
using Documents.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Documents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDocumentsInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "Connection string 'DocumentsDb' is not configured.",
                nameof(connectionString));
        }

        services.AddDbContext<DocumentsDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IDocumentRepository, DocumentRepository>();

        return services;
    }
}
