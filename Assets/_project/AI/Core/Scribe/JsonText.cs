using System.Globalization;
using System.Text;

namespace Thoth.AI
{
    /// <summary>A small JSON writer, the other half of <see cref="JsonValue"/>. No reflection, so code stripping cannot break it.</summary>
    public sealed class JsonText
    {
        private readonly StringBuilder text = new StringBuilder();
        private bool needsComma;

        public JsonText Open(char bracket)
        {
            Separate();
            text.Append(bracket);
            needsComma = false;
            return this;
        }

        public JsonText Close(char bracket)
        {
            text.Append(bracket);
            needsComma = true;
            return this;
        }

        public JsonText Name(string name)
        {
            Separate();
            Quote(name);
            text.Append(':');
            needsComma = false;
            return this;
        }

        public JsonText Value(string value)
        {
            Separate();
            if (value == null)
                text.Append("null");
            else
                Quote(value);
            needsComma = true;
            return this;
        }

        public JsonText Value(double value) => Raw(value.ToString("R", CultureInfo.InvariantCulture));

        public JsonText Value(bool value) => Raw(value ? "true" : "false");

        /// <summary>Puts in JSON that is already written.</summary>
        public JsonText Raw(string json)
        {
            Separate();
            text.Append(json);
            needsComma = true;
            return this;
        }

        public override string ToString() => text.ToString();

        private void Separate()
        {
            if (needsComma)
                text.Append(',');
        }

        private void Quote(string value)
        {
            text.Append('"');
            foreach (char letter in value)
                if (letter == '"' || letter == '\\')
                    text.Append('\\').Append(letter);
                else if (letter < ' ')
                    text.Append("\\u").Append(((int)letter).ToString("x4", CultureInfo.InvariantCulture));
                else
                    text.Append(letter);
            text.Append('"');
        }
    }
}
