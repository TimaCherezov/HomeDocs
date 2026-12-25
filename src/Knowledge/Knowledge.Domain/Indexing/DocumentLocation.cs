namespace Knowledge.Domain.Indexing;

public sealed record DocumentLocation(int? PageNumber, int? ParagraphNumber, int? SectionNumber, int? EndParagraphNumber = null);
