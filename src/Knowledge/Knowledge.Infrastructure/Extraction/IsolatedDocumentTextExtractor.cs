using System.Diagnostics;
using System.Text.Json;
using Knowledge.Application.Abstractions;
using Knowledge.Infrastructure.Storage;

namespace Knowledge.Infrastructure.Extraction;

public sealed class IsolatedDocumentTextExtractor(string workerAssembly) : IDocumentTextExtractor
{
    public const string Command = "--extract-document";

    public async Task<IndexingResult<IReadOnlyList<LocatedText>>> ExtractAsync(
        byte[] content, string contentType, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));

        var executable = Environment.ProcessPath
            ?? throw new InvalidOperationException("The worker executable path is unavailable.");
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.Environment["DOTNET_GCHeapHardLimit"] = "0x20000000";
        if (string.Equals(Path.GetFileNameWithoutExtension(executable), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.ArgumentList.Add(workerAssembly);
        }

        startInfo.ArgumentList.Add(Command);
        startInfo.ArgumentList.Add(contentType);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the document parser.");
        Task? exchange = null;
        try
        {
            var response = JsonSerializer.DeserializeAsync<ParserResponse>(
                process.StandardOutput.BaseStream, cancellationToken: deadline.Token).AsTask();
            exchange = Task.WhenAll(
                SendAsync(process, content, deadline.Token),
                response,
                process.StandardError.BaseStream.CopyToAsync(Stream.Null, deadline.Token),
                process.WaitForExitAsync(deadline.Token));

            // Some pipe reads complete only after the child exits, even when cancelled.
            await exchange.WaitAsync(deadline.Token);
            var reply = await response;
            return process.ExitCode == 0 && reply?.Fragments is { } fragments
                ? IndexingResult<IReadOnlyList<LocatedText>>.Success(fragments)
                : IndexingResult<IReadOnlyList<LocatedText>>.Failure(reply?.ErrorCode ?? "document_parser_failed");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_parser_timeout");
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return IndexingResult<IReadOnlyList<LocatedText>>.Failure("document_parser_failed");
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException) when (process.HasExited)
                {
                }

                await process.WaitForExitAsync();
            }

            if (exchange is not null)
            {
                try
                {
                    await exchange;
                }
                catch when (exchange.IsCanceled || exchange.IsFaulted)
                {
                    // The exchange failure has already been handled by the main path.
                }
            }
        }
    }

    public static async Task RunParserAsync(string contentType)
    {
        using var input = Console.OpenStandardInput();
        using var content = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            if (content.Length + read > S3DocumentContentReader.MaxDocumentSize)
            {
                await JsonSerializer.SerializeAsync(Console.OpenStandardOutput(),
                    new ParserResponse(null, "document_too_large"));
                return;
            }

            content.Write(buffer, 0, read);
        }

        var result = new DocumentTextExtractor().Extract(content.ToArray(), contentType, CancellationToken.None);
        await JsonSerializer.SerializeAsync(Console.OpenStandardOutput(),
            new ParserResponse(result.Value, result.Error?.Code));
    }

    private static async Task SendAsync(Process process, byte[] content, CancellationToken cancellationToken)
    {
        await using var input = process.StandardInput.BaseStream;
        await input.WriteAsync(content, cancellationToken);
    }

    private sealed record ParserResponse(IReadOnlyList<LocatedText>? Fragments, string? ErrorCode);
}
