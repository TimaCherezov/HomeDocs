using System.Collections.Concurrent;
using Knowledge.Application.Abstractions;
using Knowledge.Application.Features.IndexDocument;
using Knowledge.Infrastructure;
using Knowledge.Infrastructure.Extraction;

if (args is [IsolatedDocumentTextExtractor.Command, var contentType])
{
    await IsolatedDocumentTextExtractor.RunParserAsync(contentType);
    return;
}

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddKnowledgeInfrastructure(builder.Configuration);
builder.Services.AddSingleton<IDocumentTextExtractor>(
    _ => new IsolatedDocumentTextExtractor(typeof(Program).Assembly.Location));
builder.Services.AddMediator(options =>
{
    options.Assemblies = [typeof(IndexDocumentHandler)];
    options.ServiceLifetime = ServiceLifetime.Scoped;
});

var host = builder.Build();
host.Run();
