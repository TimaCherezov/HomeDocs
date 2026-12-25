using Knowledge.Infrastructure.Extraction;
using Knowledge.Worker;

if (args is [IsolatedDocumentTextExtractor.Command, var contentType])
{
    await IsolatedDocumentTextExtractor.RunParserAsync(contentType);
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
