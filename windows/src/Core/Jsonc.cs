using System.Text.Json;

namespace Tavolozza.Core;

/// JSON with comments and trailing commas, read only to find out where things are. Changes are made in the text itself,
/// so that everything else in the file stays as its owner wrote it.
public sealed class Node
{
    /// '{', '[', '"' or 'v' for a number, true, false and null.
    public char Kind; public int Start, End;
    public readonly List<(string Key, int Start, Node Value)> Members = []; public readonly List<Node> Items = [];
    /// Of two members with the same name the last one counts.
    public Node? this[string key] => Members.LastOrDefault(m => m.Key == key).Value;

    public static Node Parse(string s)
    {
        int i = 0; Space(s, ref i); var n = Value(s, ref i, 0); Space(s, ref i); if (i != s.Length) throw Bad(i); return n;
    }
    static FormatException Bad(int i) => new($"Unexpected text at position {i}");
    static void Space(string s, ref int i)
    {
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i])) i++;
            else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; }
            else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); if (e < 0) throw Bad(i); i = e + 2; }
            else return;
        }
    }
    static Node Value(string s, ref int i, int depth)
    {
        if (i >= s.Length || depth > 100) throw Bad(i);
        var n = new Node { Start = i, Kind = s[i] };
        if (s[i] is '{' or '[')
        {
            char end = s[i++] == '{' ? '}' : ']';
            for (bool first = true; ; first = false)
            {
                Space(s, ref i); if (i >= s.Length) throw Bad(i);
                if (s[i] == end) { i++; break; }
                if (!first) { if (s[i] != ',') throw Bad(i); i++; Space(s, ref i); if (i < s.Length && s[i] == end) { i++; break; } }
                if (end == ']') { n.Items.Add(Value(s, ref i, depth + 1)); continue; }
                int k = i; if (i >= s.Length || s[i] != '"') throw Bad(i); var key = Value(s, ref i, depth + 1).Text(s);
                Space(s, ref i); if (i >= s.Length || s[i] != ':') throw Bad(i); i++; Space(s, ref i); n.Members.Add((key, k, Value(s, ref i, depth + 1)));
            }
        }
        else if (s[i] == '"')
        {
            for (i++; ; i++) { if (i >= s.Length || s[i] == '\n') throw Bad(i); if (s[i] == '\\') i++; else if (s[i] == '"') break; }
            i++; _ = Checked(s[n.Start..i], n.Start);
        }
        else
        {
            n.Kind = 'v'; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] is '-' or '+' or '.')) i++;
            Checked(s[n.Start..i], n.Start);
        }
        n.End = i; return n;
    }
    static JsonElement Checked(string part, int at) { try { return JsonSerializer.Deserialize<JsonElement>(part); } catch (JsonException) { throw Bad(at); } }
    public string Raw(string s) => s[Start..End];
    public string Text(string s) => Kind == '"' ? Checked(Raw(s), Start).GetString()! : "";

    /// Puts a member or an item first in this object or list, in the style of what is already there.
    public string Insert(string s, string part)
    {
        string eol = s.Contains("\r\n") ? "\r\n" : "\n", mine = Indent(s, Start);
        int? child = Members.Count > 0 ? Members[0].Start : Items.Count > 0 ? Items[0].Start : null;
        if (child is { } c)
        {
            int line = s.LastIndexOf('\n', c - 1) + 1; bool own = line > Start && string.IsNullOrWhiteSpace(s[line..c]);
            return s.Insert(Start + 1, own ? eol + s[line..c] + Lines(part, eol, s[line..c]) + "," : " " + Lines(part, eol, mine) + ",");
        }
        string inner = mine + (mine.Contains('\t') ? "\t" : "    ");
        return s.Insert(Start + 1, eol + inner + Lines(part, eol, inner) + (string.IsNullOrWhiteSpace(s[(Start + 1)..(End - 1)]) && !s[Start..End].Contains('\n') ? eol + mine : ""));
    }
    static string Lines(string part, string eol, string indent) => part.Replace("\n", eol + indent);
    /// The white space at the start of the line that this position is on.
    static string Indent(string s, int at) { int a = s.LastIndexOf('\n', Math.Max(0, at - 1)) + 1, b = a; while (b < at && s[b] is ' ' or '\t') b++; return s[a..b]; }

    /// Takes out what is between two positions in this object or list, with its comma.
    public string Cut(string s, int from, int to)
    {
        int a = from; while (char.IsWhiteSpace(s[a - 1])) a--;
        if (s[a..from].Contains('\n') && s[(s.LastIndexOf('\n', a - 1) + 1)..a].Contains("//")) a = from; // the line break ends a comment
        int b = to; Space(s, ref b);
        if (s[b] == ',') { b++; return s[..a] + s[b..]; }
        if (s[a - 1] == ',') return s[..(a - 1)] + s[to..];
        return s[..a] + (string.IsNullOrWhiteSpace(s[to..b]) && a == Start + 1 ? s[b..] : s[to..]);
    }
}
