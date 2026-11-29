using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Json5;
using Json5Api = Json5.Json5;

namespace MarkdownKit.PlantUml
{
    /// <summary>
    /// 把思维导图 / WBS / JSON / YAML / INI / TOML / XML 解析成同一套 <see cref="TreeDiagram"/>。
    /// 前两者是 `*` / `+` 缩进大纲，其余是嵌套数据，最终都变成"节点 + 子节点"的树。
    /// </summary>
    internal static class TreeParser
    {
        public static TreeDiagram Parse(string source, TreeKind kind)
        {
            var diagram = new TreeDiagram { Kind = kind };
            string[] lines = (source ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            // JSON / YAML 的 #highlight 与 <style> 是渲染指令，不属于数据本身
            if (kind == TreeKind.Json || kind == TreeKind.Yaml)
                lines = TreeDirectives.Extract(lines, diagram);

            if (kind == TreeKind.Json)
                new JsonReader(lines, diagram).Run();
            else if (kind == TreeKind.Yaml)
                new YamlReader(lines, diagram).Run();
            else if (kind == TreeKind.Ini)
                new IniReader(lines, diagram).Run();
            else if (kind == TreeKind.Toml)
                new TomlReader(lines, diagram).Run();
            else if (kind == TreeKind.Xml)
                new XmlReader(source ?? string.Empty, diagram).Run();
            else
                new OutlineReader(lines, diagram).Run();

            return diagram;
        }

        // ── 大纲式（mindmap / wbs）────────────────────────────────

        private sealed class OutlineReader
        {
            private readonly string[] _lines;
            private readonly TreeDiagram _diagram;
            private readonly List<TreeNode> _stack = new List<TreeNode>();

            public OutlineReader(string[] lines, TreeDiagram diagram)
            {
                _lines = lines;
                _diagram = diagram;
            }

            public void Run()
            {
                for (int i = 0; i < _lines.Length; i++)
                {
                    string line = _lines[i].Trim();
                    if (line.Length == 0 || line[0] == '\'')
                        continue;

                    if (line[0] == '@' || line[0] == '!')
                    {
                        _diagram.Known++;
                        continue;
                    }
                    if (line.StartsWith("title", StringComparison.OrdinalIgnoreCase) &&
                        (line.Length == 5 || line[5] == ' '))
                    {
                        _diagram.Title = line.Length > 5 ? line.Substring(5).Trim() : "";
                        _diagram.Known++;
                        continue;
                    }
                    if (line.StartsWith("skinparam", StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith("caption", StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith("header", StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith("footer", StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith("legend", StringComparison.OrdinalIgnoreCase))
                    {
                        _diagram.Known++;
                        continue;
                    }

                    if (Outline(line, ref i))
                        _diagram.Known++;
                    else
                        _diagram.Unknown++;
                }
            }

            /// <summary>`*` / `+` 的个数就是层级，`+` 开头表示摆到根的左边。</summary>
            private bool Outline(string line, ref int index)
            {
                int i = 0;
                bool left = line[0] == '+';
                while (i < line.Length && (line[i] == '*' || line[i] == '+'))
                    i++;
                if (i == 0)
                    return false;

                int depth = i;
                string text = line.Substring(i).Trim();

                // *: 多行节点，读到单独一行的 ;
                if (text.StartsWith(":", StringComparison.Ordinal))
                {
                    var sb = new StringBuilder(text.Substring(1).Trim());
                    while (++index < _lines.Length)
                    {
                        string t = _lines[index].Trim();
                        if (t == ";")
                            break;
                        sb.Append('\n').Append(t);
                    }
                    text = sb.ToString();
                }

                text = StripColor(text);
                if (text.Length == 0)
                    return false;

                var node = new TreeNode
                {
                    Text = text,
                    LeftSide = left && _diagram.Kind == TreeKind.MindMap
                };

                if (depth <= 1 || _stack.Count == 0)
                {
                    _diagram.Roots.Add(node);
                    _stack.Clear();
                }
                else
                {
                    while (_stack.Count >= depth)
                        _stack.RemoveAt(_stack.Count - 1);
                    _stack[_stack.Count - 1].Children.Add(node);
                }
                _stack.Add(node);
                return true;
            }

            /// <summary>去掉 `[#颜色]` 这类前缀。</summary>
            private static string StripColor(string text)
            {
                if (text.StartsWith("[", StringComparison.Ordinal))
                {
                    int close = text.IndexOf(']');
                    if (close > 0)
                        return text.Substring(close + 1).Trim();
                }
                return text;
            }
        }

        // ── JSON ─────────────────────────────────────────────────

        private sealed class JsonReader
        {
            private readonly string[] _lines;
            private readonly TreeDiagram _diagram;

            public JsonReader(string[] lines, TreeDiagram diagram)
            {
                _lines = lines;
                _diagram = diagram;
            }

            /// <summary>
            /// 用内置 JSON5 库解析后直接铺成键值表。注释、字符串原引号不再保留，
            /// 数字按原文拼写（如 0x10）展示；解析失败时按空表处理，不阻塞预览。
            /// </summary>
            public void Run()
            {
                var sb = new StringBuilder();
                foreach (string raw in _lines)
                {
                    string trimmed = raw.Trim();
                    // PlantUML 指令行不属于数据
                    if (trimmed.StartsWith("@start", StringComparison.OrdinalIgnoreCase)
                        || trimmed.StartsWith("@end", StringComparison.OrdinalIgnoreCase)
                        || trimmed.StartsWith("!", StringComparison.Ordinal))
                        continue;
                    // PlantUML 注释：行首单引号且不像 JSON5 数据行
                    if (raw.Length > 0 && raw[0] == '\'' && !LooksLikeSingleQuotedData(raw))
                        continue;
                    sb.Append(StripHashComment(raw)).Append('\n');
                }

                TreeNode root;
                try
                {
                    Json5Value value = Json5Api.Parse(sb.ToString());
                    root = value is Json5Object || value is Json5Array
                        ? TableOf(value)
                        : new TreeNode { IsTable = true };
                }
                catch
                {
                    root = new TreeNode { IsTable = true };
                }

                _diagram.Roots.Add(root);
                _diagram.Known = root.Rows.Count > 0 ? 1 : 0;
                _diagram.Unknown = 0;
            }

            /// <summary>对象 / 数组铺成一张表；标量作为值填进当前行。</summary>
            private static TreeNode TableOf(Json5Value value)
            {
                var table = new TreeNode { IsTable = true };

                Json5Object obj = value as Json5Object;
                if (obj != null)
                {
                    foreach (KeyValuePair<string, Json5Value> pair in obj)
                        table.Rows.Add(RowOf(pair.Key, pair.Value));
                    return table;
                }

                int index = 0;
                foreach (Json5Value item in (Json5Array)value)
                    table.Rows.Add(RowOf((index++).ToString(CultureInfo.InvariantCulture), item));
                return table;
            }

            private static TreeNode RowOf(string key, Json5Value value)
            {
                if (value is Json5Object || value is Json5Array)
                    return new TreeNode { Text = key, Value = "", Nested = TableOf(value) };
                return new TreeNode { Text = key, Value = ScalarOf(value) };
            }

            /// <summary>标量按值输出；数字优先用解析时保留的原文拼写。</summary>
            private static string ScalarOf(Json5Value value)
            {
                if (value == null)
                    return "";

                Json5Number number = value as Json5Number;
                if (number != null)
                    return number.Raw ?? ((double)number).ToString(CultureInfo.InvariantCulture);

                Json5String text = value as Json5String;
                if (text != null)
                    return (string)text;

                Json5Boolean boolean = value as Json5Boolean;
                if (boolean != null)
                    return ((bool)boolean) ? "true" : "false";

                if (value is Json5Null)
                    return "null";

                return value.ToString();
            }

            /// <summary>去掉字符串外的 # 行内注释（非标准写法，沿用旧预览的容忍度）。</summary>
            private static string StripHashComment(string line)
            {
                char quote = '\0';
                bool escape = false;
                for (int i = 0; i < line.Length; i++)
                {
                    char c = line[i];
                    if (escape)
                    {
                        escape = false;
                        continue;
                    }
                    if (quote != '\0')
                    {
                        if (c == '\\')
                            escape = true;
                        else if (c == quote)
                            quote = '\0';
                        continue;
                    }
                    if (c == '"' || c == '\'')
                    {
                        quote = c;
                        continue;
                    }
                    if (c == '#' && (i == 0 || char.IsWhiteSpace(line[i - 1])))
                        return line.Substring(0, i);
                }
                return line;
            }

            // 列首的单引号既可能是 PlantUML 注释，也可能是 JSON5 顶格的单引号键/值。
            // 右引号后面只允许空白再跟 : , ] } / 或行尾，才按数据行处理，否则当注释跳过。
            // 行内没有右引号时，行尾未转义的反斜杠表示字符串续到下一行，也算数据行。
            private static bool LooksLikeSingleQuotedData(string line)
            {
                bool escape = false;
                int closing = -1;
                for (int i = 1; i < line.Length; i++)
                {
                    char c = line[i];
                    if (escape)
                    {
                        escape = false;
                        continue;
                    }
                    if (c == '\\')
                    {
                        escape = true;
                        continue;
                    }
                    if (c == '\'')
                    {
                        closing = i;
                        break;
                    }
                }

                if (closing < 0)
                {
                    int j = line.Length - 1;
                    while (j >= 0 && (line[j] == ' ' || line[j] == '\t' || line[j] == '\r'))
                        j--;
                    int backslashes = 0;
                    for (; j >= 0 && line[j] == '\\'; j--)
                        backslashes++;
                    return backslashes % 2 == 1;
                }

                for (int i = closing + 1; i < line.Length; i++)
                {
                    char c = line[i];
                    if (c == ' ' || c == '\t' || c == '\r')
                        continue;
                    return c == ':' || c == ',' || c == ']' || c == '}' || c == '/' || c == '#';
                }
                return true;
            }

        }

        // ── YAML ─────────────────────────────────────────────────

        private sealed class YamlReader
        {
            private readonly string[] _lines;
            private readonly TreeDiagram _diagram;

            public YamlReader(string[] lines, TreeDiagram diagram)
            {
                _lines = lines;
                _diagram = diagram;
            }

            public void Run()
            {
                // 先把源码里真正的内容行收集起来，带上缩进；
                // 键上方的注释先攒着，挂到紧挨着的下一个内容行上，遇空行即断开
                var items = new List<YamlItem>();
                var pending = new List<string>();
                foreach (string raw in _lines)
                {
                    string t = raw.Trim();
                    if (t.Length == 0)
                    {
                        pending.Clear();
                        continue;
                    }
                    if (t[0] == '#')
                    {
                        pending.Add(CommentText(t));
                        continue;
                    }
                    if (t.StartsWith("@start", StringComparison.OrdinalIgnoreCase)
                        || t.StartsWith("@end", StringComparison.OrdinalIgnoreCase)
                        || t.StartsWith("!", StringComparison.Ordinal))
                        continue;
                    items.Add(new YamlItem
                    {
                        Indent = Indent(raw),
                        Text = t,
                        Note = pending.Count == 0 ? null : string.Join("\n", pending)
                    });
                    pending.Clear();
                }

                int index = 0;
                var table = new TreeNode { IsTable = true };
                table.Rows.AddRange(ParseBlock(items, ref index, items.Count > 0 ? items[0].Indent : 0));
                _diagram.Roots.Add(table);
                _diagram.Known = table.Rows.Count > 0 ? 1 : 0;
                _diagram.Unknown = 0;
            }

            /// <summary>一条内容行；Note 是它上方紧邻的注释。</summary>
            private sealed class YamlItem
            {
                public int Indent;
                public string Text;
                public string Note;
            }

            /// <summary>去掉注释行开头的 # 与空白；`## 分区` 也只留正文。</summary>
            private static string CommentText(string trimmed)
            {
                int i = 0;
                while (i < trimmed.Length && trimmed[i] == '#')
                    i++;
                return trimmed.Substring(i).Trim();
            }

            /// <summary>拆出行尾注释（`#` 前须是空白，引号内的不算），返回注释文字。</summary>
            private static string SplitInlineComment(ref string text)
            {
                bool single = false;
                bool doubleQuote = false;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (c == '\'' && !doubleQuote)
                        single = !single;
                    else if (c == '"' && !single && (i == 0 || text[i - 1] != '\\'))
                        doubleQuote = !doubleQuote;
                    else if (c == '#' && !single && !doubleQuote
                        && (i == 0 || text[i - 1] == ' ' || text[i - 1] == '\t'))
                    {
                        string comment = text.Substring(i + 1).Trim();
                        text = text.Substring(0, i).TrimEnd();
                        return comment.Length == 0 ? null : comment;
                    }
                }
                return null;
            }

            private static string MergeNote(string above, string inline)
            {
                if (string.IsNullOrEmpty(inline))
                    return string.IsNullOrEmpty(above) ? null : above;
                return string.IsNullOrEmpty(above) ? inline : above + "\n" + inline;
            }

            private static int Indent(string raw)
            {
                // 官方把空格和制表符都算一层缩进；文档示例大量使用 Tab
                int n = 0;
                while (n < raw.Length && (raw[n] == ' ' || raw[n] == '\t'))
                    n++;
                return n;
            }

            /// <summary>同缩进的一组行。值是空、下一行缩进更深的，就是嵌套对象。</summary>
            private List<TreeNode> ParseBlock(List<YamlItem> items, ref int index, int indent)
            {
                var rows = new List<TreeNode>();
                while (index < items.Count)
                {
                    int cur = items[index].Indent;
                    if (cur != indent)
                        break;

                    string line = items[index].Text;
                    string note = MergeNote(items[index].Note, SplitInlineComment(ref line));
                    index++;

                    // "- xxx" 列表项
                    if (line.StartsWith("- ", StringComparison.Ordinal) || line == "-")
                    {
                        string text = line.Length > 2 ? line.Substring(2).Trim() : "";
                        var item = new TreeNode { Text = rows.Count.ToString(), Value = text, Note = note };
                        if (text.Length == 0 && index < items.Count && items[index].Indent > cur)
                        {
                            var nested = new TreeNode { IsTable = true };
                            nested.Rows.AddRange(ParseBlock(items, ref index, items[index].Indent));
                            item.Nested = nested;
                        }
                        rows.Add(item);
                        continue;
                    }

                    int colon = line.IndexOf(':');
                    if (colon < 0)
                        continue;
                    string key = line.Substring(0, colon).Trim();
                    string value = line.Substring(colon + 1).Trim();
                    var row = new TreeNode { Text = key, Value = value, Note = note };
                    if (value.Length == 0 && index < items.Count && items[index].Indent > cur)
                    {
                        var nested = new TreeNode { IsTable = true };
                        nested.Rows.AddRange(ParseBlock(items, ref index, items[index].Indent));
                        row.Nested = nested;
                    }
                    rows.Add(row);
                }
                return rows;
            }
        }
    }
}
