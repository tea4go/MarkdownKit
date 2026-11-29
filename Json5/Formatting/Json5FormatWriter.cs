using System.Collections.Generic;
using System.Text;

namespace Json5
{
    /// <summary>
    /// Lays out a token stream produced by <see cref="Json5FormatScanner"/>, preserving comments and the
    /// original spelling of values while normalizing whitespace and indentation.
    /// </summary>
    internal static class Json5FormatWriter
    {
        public static string Write(List<Json5FormatToken> tokens, Json5FormatOptions options)
        {
            Json5FormatOptions opts = options ?? new Json5FormatOptions();
            bool pretty = opts.IndentWidth > 0;
            string indentUnit = pretty ? new string(opts.IndentChar, opts.IndentWidth) : "";

            StringBuilder sb = new StringBuilder();
            Stack<bool> containers = new Stack<bool>();
            int level = 0;
            bool atLineStart = true;
            bool needSpace = false;

            for (int i = 0; i < tokens.Count; i++)
            {
                Json5FormatToken token = tokens[i];

                switch (token.Kind)
                {
                    case Json5FormatTokenKind.OpenObject:
                    case Json5FormatTokenKind.OpenArray:
                        {
                            bool isEmpty = IsEmptyContainer(tokens, i);

                            if (atLineStart)
                                AppendIndent(sb, indentUnit, level);

                            sb.Append(token.Kind == Json5FormatTokenKind.OpenObject ? '{' : '[');
                            containers.Push(!isEmpty);
                            needSpace = false;

                            if (isEmpty)
                            {
                                atLineStart = false;
                            }
                            else if (pretty)
                            {
                                level++;
                                sb.Append('\n');
                                atLineStart = true;
                            }
                            else
                            {
                                atLineStart = false;
                            }

                            break;
                        }

                    case Json5FormatTokenKind.CloseObject:
                    case Json5FormatTokenKind.CloseArray:
                        {
                            bool nonEmpty = containers.Count > 0 && containers.Pop();

                            if (pretty && nonEmpty)
                            {
                                level--;
                                if (!atLineStart)
                                    sb.Append('\n');

                                AppendIndent(sb, indentUnit, level);
                            }
                            else if (atLineStart)
                            {
                                AppendIndent(sb, indentUnit, level);
                            }

                            sb.Append(token.Kind == Json5FormatTokenKind.CloseObject ? '}' : ']');
                            needSpace = false;
                            atLineStart = false;
                            break;
                        }

                    case Json5FormatTokenKind.Comma:
                        {
                            if (IsTrailingComma(tokens, i))
                            {
                                needSpace = false;
                                break;
                            }

                            if (pretty && atLineStart)
                                AppendIndent(sb, indentUnit, level);

                            sb.Append(',');
                            needSpace = false;

                            if (pretty)
                            {
                                sb.Append('\n');
                                atLineStart = true;
                            }
                            else
                            {
                                atLineStart = false;
                            }

                            break;
                        }

                    case Json5FormatTokenKind.Colon:
                        sb.Append(':');
                        if (pretty)
                            sb.Append(' ');

                        needSpace = false;
                        atLineStart = false;
                        break;

                    case Json5FormatTokenKind.Value:
                        if (atLineStart)
                            AppendIndent(sb, indentUnit, level);
                        else if (needSpace)
                            sb.Append(' ');

                        sb.Append(token.Text);
                        needSpace = false;
                        atLineStart = false;
                        break;

                    case Json5FormatTokenKind.LineComment:
                        if (atLineStart)
                            AppendIndent(sb, indentUnit, level);
                        else
                            sb.Append(' ');

                        sb.Append(token.Text);
                        sb.Append('\n');
                        needSpace = false;
                        atLineStart = true;
                        break;

                    case Json5FormatTokenKind.BlockComment:
                        if (atLineStart)
                            AppendIndent(sb, indentUnit, level);
                        else
                            sb.Append(' ');

                        sb.Append(token.Text);
                        needSpace = true;
                        atLineStart = false;
                        break;
                }
            }

            return sb.ToString();
        }

        private static bool IsEmptyContainer(List<Json5FormatToken> tokens, int index)
        {
            int next = index + 1;
            if (next >= tokens.Count)
                return false;

            Json5FormatTokenKind expectedClose = tokens[index].Kind == Json5FormatTokenKind.OpenObject
                ? Json5FormatTokenKind.CloseObject
                : Json5FormatTokenKind.CloseArray;

            return tokens[next].Kind == expectedClose;
        }

        private static bool IsTrailingComma(List<Json5FormatToken> tokens, int index)
        {
            for (int i = index + 1; i < tokens.Count; i++)
            {
                Json5FormatTokenKind kind = tokens[i].Kind;
                if (kind == Json5FormatTokenKind.LineComment || kind == Json5FormatTokenKind.BlockComment)
                    continue;

                return kind == Json5FormatTokenKind.CloseObject || kind == Json5FormatTokenKind.CloseArray;
            }

            return false;
        }

        private static void AppendIndent(StringBuilder sb, string indentUnit, int level)
        {
            for (int i = 0; i < level; i++)
                sb.Append(indentUnit);
        }
    }
}
