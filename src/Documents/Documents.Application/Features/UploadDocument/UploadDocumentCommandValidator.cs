using Documents.Domain.Documents;
using FluentValidation;

namespace Documents.Application.Features.UploadDocument;

public sealed class UploadDocumentCommandValidator : AbstractValidator<UploadDocumentCommand>
{
    public UploadDocumentCommandValidator()
    {
        RuleFor(x => x.FileName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage("Файл обязателен.")
            .MaximumLength(DocumentFileRules.MaxFileNameLength)
            .WithMessage($"Имя файла не должно превышать {DocumentFileRules.MaxFileNameLength} символов.")
            .Must((command, fileName) =>
                DocumentFileRules.IsAllowedFile(fileName, command.ContentType))
            .WithMessage("Поддерживаются только файлы PDF и DOCX.");

        RuleFor(x => x.SizeBytes)
            .GreaterThan(0)
            .WithMessage("Файл обязателен.")
            .LessThanOrEqualTo(DocumentFileRules.MaxSizeBytes)
            .WithMessage($"Размер файла не должен превышать {DocumentFileRules.MaxSizeBytes / (1024 * 1024)} МБ.");

        RuleFor(x => x.Content)
            .NotNull()
            .WithMessage("Файл обязателен.")
            .MustAsync(HasValidSignatureAsync)
            .WithMessage("Содержимое файла не соответствует формату PDF или DOCX.");
    }

    private static async Task<bool> HasValidSignatureAsync(
        UploadDocumentCommand command,
        Stream? content,
        CancellationToken cancellationToken)
    {
        if (content is null || !content.CanSeek)
        {
            return false;
        }

        var originalPosition = content.Position;
        var header = new byte[5];

        try
        {
            var bytesRead = await content.ReadAsync(header.AsMemory(), cancellationToken);
            return DocumentFileRules.HasValidSignature(
                header.AsSpan(0, bytesRead),
                command.ContentType);
        }
        finally
        {
            content.Position = originalPosition;
        }
    }
}
