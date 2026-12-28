using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Thoth.AI
{
    public sealed class AIDataException : Exception
    {
        public AIDataException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// A small read-only JSON reader. The core cannot use UnityEngine.JsonUtility, and parsing by hand avoids
    /// reflection, which WebGL code stripping can break. Every value knows its path, for clear error messages.
    /// </summary>
    public sealed class JsonValue
    {
        private readonly object value;
        private readonly string path;

        private JsonValue(object value, string path)
        {
            this.value = value;
            this.path = path;
        }

        public static JsonValue Parse(string text, string name = "json") => new Reader(text, name).ReadDocument();

        public bool IsNull => value == null;
        /// <summary>True for "true" and "false".</summary>
        internal bool IsFlag => value is bool;

        public JsonValue this[string key] =>
            Find(key) ?? throw new AIDataException($"{path}.{key} is missing.");

        /// <summary>Returns null when the key is missing.</summary>
        public JsonValue Find(string key) => Members.TryGetValue(key, out var found) ? found : null;

        public IReadOnlyDictionary<string, JsonValue> Members => Read<Dictionary<string, JsonValue>>("an object");
        public IReadOnlyList<JsonValue> Items => Read<List<JsonValue>>("a list");
        public string AsString() => Read<string>("text");
        public double AsDouble() => Read<double>("a number");
        public bool AsBool() => Read<bool>("true or false");

        public int AsInt()
        {
            double number = AsDouble();
            if (number != Math.Floor(number) || Math.Abs(number) > int.MaxValue)
                throw new AIDataException($"{path} should be a whole number.");
            return (int)number;
        }

        private T Read<T>(string expected) =>
            value is T typed ? typed : throw new AIDataException($"{path} should be {expected}.");

        private sealed class Reader
        {
            private const int MaxDepth = 64;
            private readonly string text;
            private readonly string name;
            private int at;
            private int depth;

            public Reader(string text, string name)
            {
                this.text = text ?? "";
                this.name = name;
                if (this.text.Length > 0 && this.text[0] == '\uFEFF')
                    at = 1;
            }

            public JsonValue ReadDocument()
            {
                var result = ReadValue(name);
                SkipSpace();
                if (at < text.Length)
                    throw Error("has unexpected text after the end");
                return result;
            }

            private JsonValue ReadValue(string path)
            {
                SkipSpace();
                if (at >= text.Length)
                    throw Error("ends too early");
                if (++depth > MaxDepth)
                    throw Error("is nested too deeply");

                object parsed;
                switch (text[at])
                {
                    case '{':
                        parsed = ReadObject(path);
                        break;
                    case '[':
                        parsed = ReadList(path);
                        break;
                    case '"':
                        parsed = ReadString();
                        break;
                    case 't':
                        parsed = ReadWord("true", true);
                        break;
                    case 'f':
                        parsed = ReadWord("false", false);
                        break;
                    case 'n':
                        parsed = ReadWord("null", null);
                        break;
                    default:
                        parsed = ReadNumber();
                        break;
                }
                depth--;
                return new JsonValue(parsed, path);
            }

            private Dictionary<string, JsonValue> ReadObject(string path)
            {
                var members = new Dictionary<string, JsonValue>();
                at++;
                if (Accept('}'))
                    return members;
                do
                {
                    SkipSpace();
                    if (at >= text.Length || text[at] != '"')
                        throw Error("needs a name in quotes");
                    string key = ReadString();
                    Expect(':');
                    if (members.ContainsKey(key))
                        throw Error($"has \"{key}\" twice");
                    members.Add(key, ReadValue(path + "." + key));
                } while (Accept(','));
                Expect('}');
                return members;
            }

            private List<JsonValue> ReadList(string path)
            {
                var items = new List<JsonValue>();
                at++;
                if (Accept(']'))
                    return items;
                do
                    items.Add(ReadValue($"{path}[{items.Count}]"));
                while (Accept(','));
                Expect(']');
                return items;
            }

            private string ReadString()
            {
                var result = new StringBuilder();
                at++;
                while (at < text.Length)
                {
                    char letter = text[at++];
                    if (letter == '"')
                        return result.ToString();
                    if (letter < ' ')
                        throw Error("has a line break or control character inside text");
                    result.Append(letter == '\\' ? ReadEscape() : letter);
                }
                throw Error("has text without a closing quote");
            }

            private char ReadEscape()
            {
                char letter = at < text.Length ? text[at++] : '\0';
                switch (letter)
                {
                    case '"':
                    case '\\':
                    case '/':
                        return letter;
                    case 'b':
                        return '\b';
                    case 'f':
                        return '\f';
                    case 'n':
                        return '\n';
                    case 'r':
                        return '\r';
                    case 't':
                        return '\t';
                    case 'u':
                        if (at + 4 <= text.Length && ushort.TryParse(text.Substring(at, 4),
                                NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code))
                        {
                            at += 4;
                            return (char)code;
                        }
                        break;
                }
                throw Error("has an unknown escape");
            }

            private object ReadWord(string word, object result)
            {
                if (string.CompareOrdinal(text, at, word, 0, word.Length) != 0)
                    throw Error("has an unknown word");
                at += word.Length;
                return result;
            }

            private object ReadNumber()
            {
                int start = at;
                while (at < text.Length && (char.IsDigit(text[at]) || "+-.eE".IndexOf(text[at]) >= 0))
                    at++;
                if (at > start && double.TryParse(text.Substring(start, at - start), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double number))
                    return number;
                at = start;
                throw Error("has something that is not a value");
            }

            private bool Accept(char expected)
            {
                SkipSpace();
                if (at >= text.Length || text[at] != expected)
                    return false;
                at++;
                return true;
            }

            private void Expect(char expected)
            {
                if (!Accept(expected))
                    throw Error($"needs '{expected}'");
            }

            private void SkipSpace()
            {
                while (at < text.Length && (text[at] == ' ' || text[at] == '\n' || text[at] == '\r' || text[at] == '\t'))
                    at++;
            }

            private AIDataException Error(string problem)
            {
                int line = 1;
                for (int i = 0; i < at && i < text.Length; i++)
                    if (text[i] == '\n')
                        line++;
                return new AIDataException($"{name} {problem} (line {line}).");
            }
        }
    }
}
