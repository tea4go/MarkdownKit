using System;
using System.Collections.Generic;
using System.Globalization;

namespace Json5
{
    /// <summary>
    /// A single lexical item produced by <see cref="Json5FormatScanner"/>.
    /// </summary>
    internal enum Json5FormatTokenKind
    {
        OpenObject,
        CloseObject,
        OpenArray,
        CloseArray,
        Comma,
        Colon,
        Value,
        LineComment,
        BlockComment,
    }

    /// <summary>
    /// A lexical item with its original text. Comments and values are kept verbatim so that formatting only
    /// changes whitespace and line layout.
    /// </summary>
    internal sealed class Json5FormatToken
    {
        public Json5FormatToken(Json5FormatTokenKind kind, string text)
        {
            this.Kind = kind;
            this.Text = text;
        }

        public Json5FormatTokenKind Kind { get; private set; }

        public string Text { get; private set; }
    }

    /// <summary>
    /// Splits JSON5 text into tokens while preserving the original spelling of values and comments.
    /// The input must already be syntactically valid (for example, validated by <see cref="Json5.Parse"/>).
    /// </summary>
    internal sealed class Json5FormatScanner
    {
        private readonly string input;
        private int index;
        private int line = 1;
        private int column = 1;

        private Json5FormatScanner(string input)
        {
            this.input = input;
        }

        public static List<Json5FormatToken> Scan(string input)
        {
            return new Json5FormatScanner(input ?? "").ScanAll();
        }

        private bool AtEnd
        {
            get { return this.index >= this.input.Length; }
        }

        private char Current
        {
            get { return this.input[this.index]; }
        }

        private List<Json5FormatToken> ScanAll()
        {
            List<Json5FormatToken> tokens = new List<Json5FormatToken>();

            while (true)
            {
                SkipWhitespace();
                if (this.AtEnd)
                    return tokens;

                char c = this.Current;
                switch (c)
                {
                    case '{':
                        tokens.Add(Single(Json5FormatTokenKind.OpenObject));
                        break;
                    case '}':
                        tokens.Add(Single(Json5FormatTokenKind.CloseObject));
                        break;
                    case '[':
                        tokens.Add(Single(Json5FormatTokenKind.OpenArray));
                        break;
                    case ']':
                        tokens.Add(Single(Json5FormatTokenKind.CloseArray));
                        break;
                    case ',':
                        tokens.Add(Single(Json5FormatTokenKind.Comma));
                        break;
                    case ':':
                        tokens.Add(Single(Json5FormatTokenKind.Colon));
                        break;
                    case '"':
                    case '\'':
                        tokens.Add(ReadQuotedString(c));
                        break;
                    case '`':
                        tokens.Add(ReadBacktickString());
                        break;
                    case '/':
                        if (Peek(1) == '/')
                            tokens.Add(ReadLineComment());
                        else if (Peek(1) == '*')
                            tokens.Add(ReadBlockComment());
                        else
                            tokens.Add(ReadLiteral());
                        break;
                    default:
                        tokens.Add(ReadLiteral());
                        break;
                }
            }
        }

        private Json5FormatToken Single(Json5FormatTokenKind kind)
        {
            string text = this.Current.ToString();
            this.Advance();
            return new Json5FormatToken(kind, text);
        }

        private Json5FormatToken ReadQuotedString(char quote)
        {
            int start = this.index;
            this.Advance();

            while (true)
            {
                if (this.AtEnd)
                    throw new Json5UnexpectedEndOfInputException(this.line, this.column);

                char c = this.Current;
                if (c == quote)
                {
                    this.Advance();
                    break;
                }

                if (c == '\\')
                {
                    this.Advance();
                    if (this.AtEnd)
                        throw new Json5UnexpectedEndOfInputException(this.line, this.column);

                    // Advance() consumes a CRLF pair as a single unit, so line continuations stay intact.
                    this.Advance();
                    continue;
                }

                this.Advance();
            }

            return new Json5FormatToken(Json5FormatTokenKind.Value, this.input.Substring(start, this.index - start));
        }

        private Json5FormatToken ReadBacktickString()
        {
            int start = this.index;
            this.Advance();

            while (true)
            {
                if (this.AtEnd)
                    throw new Json5UnexpectedEndOfInputException(this.line, this.column);

                if (this.Current == '`')
                {
                    this.Advance();
                    break;
                }

                this.Advance();
            }

            return new Json5FormatToken(Json5FormatTokenKind.Value, this.input.Substring(start, this.index - start));
        }

        private Json5FormatToken ReadLineComment()
        {
            int start = this.index;
            this.Advance();
            this.Advance();

            while (!this.AtEnd)
            {
                char c = this.Current;
                if (c == '\n' || c == '\r' || (int)c == 0x2028 || (int)c == 0x2029)
                    break;

                this.Advance();
            }

            return new Json5FormatToken(Json5FormatTokenKind.LineComment,
                this.input.Substring(start, this.index - start));
        }

        private Json5FormatToken ReadBlockComment()
        {
            int start = this.index;
            int startLine = this.line;
            int startColumn = this.column;

            this.Advance();
            this.Advance();

            while (true)
            {
                if (this.AtEnd)
                    throw new Json5UnexpectedEndOfInputException(startLine, startColumn);

                if (this.Current == '*' && Peek(1) == '/')
                {
                    this.Advance();
                    this.Advance();
                    break;
                }

                this.Advance();
            }

            return new Json5FormatToken(Json5FormatTokenKind.BlockComment,
                this.input.Substring(start, this.index - start));
        }

        private Json5FormatToken ReadLiteral()
        {
            int start = this.index;

            while (!this.AtEnd)
            {
                char c = this.Current;
                if (IsWhitespace(c) || IsPunctuator(c) || c == '"' || c == '\'' || c == '`' || c == '/')
                    break;

                this.Advance();
            }

            if (this.index == start)
            {
                // A stray '/' that does not start a comment. Keep it as its own token so we never loop forever.
                this.Advance();
            }

            return new Json5FormatToken(Json5FormatTokenKind.Value, this.input.Substring(start, this.index - start));
        }

        private void SkipWhitespace()
        {
            while (!this.AtEnd && IsWhitespace(this.Current))
                this.Advance();
        }

        private static bool IsWhitespace(char c)
        {
            if (char.IsWhiteSpace(c))
                return true;

            if ((int)c == 0xFEFF)
                return true;

            return char.GetUnicodeCategory(c) == UnicodeCategory.SpaceSeparator;
        }

        private static bool IsPunctuator(char c)
        {
            return c == '{' || c == '}' || c == '[' || c == ']' || c == ',' || c == ':';
        }

        private char Peek(int offset)
        {
            int i = this.index + offset;
            return i < this.input.Length ? this.input[i] : '\0';
        }

        private void Advance()
        {
            char c = this.input[this.index];
            this.index += 1;

            if (c == '\r')
            {
                // Treat CRLF as a single line break.
                if (!this.AtEnd && this.input[this.index] == '\n')
                    this.index += 1;

                this.line += 1;
                this.column = 1;
            }
            else if (c == '\n' || (int)c == 0x2028 || (int)c == 0x2029)
            {
                this.line += 1;
                this.column = 1;
            }
            else
            {
                this.column += 1;
            }
        }
    }
}
