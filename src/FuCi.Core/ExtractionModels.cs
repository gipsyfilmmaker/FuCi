using System;
using System.Collections.Generic;

namespace FuCi.Core
{
    /// <summary>从文档或名词猎手清单里得到的一个候选词。</summary>
    public sealed class ExtractedNoun
    {
        public string Text { get; private set; }
        public int Count { get; private set; }
        public string TypeName { get; private set; }
        public int DocumentCount { get; private set; }
        public string Source { get; private set; }

        public ExtractedNoun(string text, int count, string typeName, int documentCount, string source)
        {
            Text = text ?? string.Empty;
            Count = count < 0 ? 0 : count;
            TypeName = string.IsNullOrEmpty(typeName) ? "名词" : typeName;
            DocumentCount = documentCount < 0 ? 0 : documentCount;
            Source = string.IsNullOrEmpty(source) ? "文档提取" : source;
        }
    }

    public sealed class DocumentExtractionSummary
    {
        public string FileName { get; private set; }
        public int CharacterCount { get; private set; }
        public string Error { get; private set; }

        public DocumentExtractionSummary(string fileName, int characterCount, string error)
        {
            FileName = fileName ?? string.Empty;
            CharacterCount = characterCount;
            Error = error ?? string.Empty;
        }

        public bool Failed
        {
            get { return Error.Length > 0; }
        }
    }

    public sealed class NounExtractionResult
    {
        public IList<ExtractedNoun> Candidates { get; private set; }
        public IList<DocumentExtractionSummary> Documents { get; private set; }
        public IList<string> Warnings { get; private set; }
        public int TotalCharacters { get; private set; }
        public int FailedFileCount { get; private set; }
        public int TextCandidateCount { get; private set; }

        public NounExtractionResult(IList<ExtractedNoun> candidates, IList<DocumentExtractionSummary> documents,
            IList<string> warnings, int totalCharacters, int failedFileCount, int textCandidateCount)
        {
            Candidates = candidates;
            Documents = documents;
            Warnings = warnings;
            TotalCharacters = totalCharacters;
            FailedFileCount = failedFileCount;
            TextCandidateCount = textCandidateCount;
        }
    }

    /// <summary>可以直接展示给用户的文档读取错误。</summary>
    public sealed class DocumentExtractionException : Exception
    {
        public DocumentExtractionException(string message) : base(message) { }
        public DocumentExtractionException(string message, Exception inner) : base(message, inner) { }
    }
}
