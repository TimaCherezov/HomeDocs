using Documents.Api.ErrorHandling;
using Documents.Application.Common.Behaviors;
using Documents.Application.Features.UploadDocument;
using Documents.Infrastructure;
using Documents.Infrastructure.Outbox;
using Documents.Infrastructure.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

builder.Services.AddScoped<IValidator<UploadDocumentCommand>, UploadDocumentCommandValidator>();

builder.Services.Configure<ObjectStorageOptions>(
    builder.Configuration.GetRequiredSection(ObjectStorageOptions.Section));

builder.Services.Configure<KafkaOptions>(
    builder.Configuration.GetRequiredSection(KafkaOptions.Section));

builder.Services.AddDocumentsInfrastructure(
    builder.Configuration.GetConnectionString("DocumentsDb")
    ?? throw new InvalidOperationException("Connection string 'DocumentsDb' is not configured."));

builder.Services.AddMediator(options =>
{
    options.Assemblies = [typeof(UploadDocumentHandler)];
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.PipelineBehaviors = [typeof(ValidationBehavior<,>)];
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("HomeDocs Documents API"));
}

app.MapControllers();

app.Run();
