using Knowledge.Application.Abstractions;

namespace Knowledge.Application.Features.IndexDocument;

public sealed class DocumentChunker(ChunkingOptions options)
{
    public IEnumerable<LocatedText> Split(
        IEnumerable<LocatedText> fragments,
        CancellationToken cancellationToken)
    {
        foreach (var fragment in JoinParagraphs(fragments, cancellationToken))
        {
            var text = fragment.Text;

            for (var start = 0; start < text.Length;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var end = Math.Min(start + options.Size, text.Length);
                if (end < text.Length)
                {
                    end = FindBoundary(text, start, end);
                    if (char.IsHighSurrogate(text[end - 1]) && char.IsLowSurrogate(text[end]))
                    {
                        end--;
                    }
                }

                var chunk = text[start..end].Trim();
                if (chunk.Length > 0)
                {
                    yield return new LocatedText(chunk, fragment.Location);
                }

                if (end == text.Length)
                {
                    break;
                }

                var next = Math.Max(start + 1, end - options.Overlap);
                if (char.IsLowSurrogate(text[next]) && char.IsHighSurrogate(text[next - 1]))
                {
                    next += next - 1 > start ? -1 : 1;
                }

                start = next;
            }
        }
    }

    private IEnumerable<LocatedText> JoinParagraphs(
        IEnumerable<LocatedText> fragments, CancellationToken cancellationToken)
    {
        LocatedText? pending = null;
        foreach (var fragment in fragments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normalized = fragment.Text.ReplaceLineEndings("\n").Replace("\0", string.Empty).Trim();
            if (normalized.Length == 0)
            {
                continue;
            }

            if (pending?.Location.ParagraphNumber is not null
                && fragment.Location.ParagraphNumber is not null
                && pending.Location.SectionNumber == fragment.Location.SectionNumber
                && pending.Text.Length + 1 + normalized.Length <= options.Size)
            {
                pending = new LocatedText(pending.Text + "\n" + normalized,
                    pending.Location with { EndParagraphNumber = fragment.Location.ParagraphNumber });
                continue;
            }

            if (pending is not null)
            {
                yield return pending;
            }

            pending = new LocatedText(normalized, fragment.Location);
        }

        if (pending is not null)
        {
            yield return pending;
        }
    }

    private int FindBoundary(string text, int start, int end)
    {
        var minimum = start + Math.Max(options.Size / 2, options.Overlap + 2);
        for (var i = end - 1; i >= minimum; i--)
        {
            if (text[i] == '\n')
            {
                return i + 1;
            }
        }

        for (var i = end - 1; i >= minimum; i--)
        {
            if (char.IsWhiteSpace(text[i]) && text[i - 1] is '.' or '!' or '?' or '…')
            {
                return i + 1;
            }
        }

        for (var i = end - 1; i >= minimum; i--)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i + 1;
            }
        }

        return end;
    }
}
