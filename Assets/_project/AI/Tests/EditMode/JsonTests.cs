using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class JsonTests
    {
        [Test]
        public void ReadsEveryKindOfValue()
        {
            var json = JsonValue.Parse("﻿{\"a\": [1, -2.5e1], \"b\": {\"c\": true, \"d\": null}, \"e\": \"x\"}");

            Assert.That(json["a"].Items[0].AsInt(), Is.EqualTo(1));
            Assert.That(json["a"].Items[1].AsDouble(), Is.EqualTo(-25));
            Assert.That(json["b"]["c"].AsBool(), Is.True);
            Assert.That(json["b"]["d"].IsNull, Is.True);
            Assert.That(json["e"].AsString(), Is.EqualTo("x"));
            Assert.That(json.Find("missing"), Is.Null);
        }

        [Test]
        public void ReadsArabicAndEscapes()
        {
            var json = JsonValue.Parse("[\"مية\", \"\\u0645\\n\\\"\"]");
            Assert.That(json.Items[0].AsString(), Is.EqualTo("مية"));
            Assert.That(json.Items[1].AsString(), Is.EqualTo("م\n\""));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\" 1}")]
        [TestCase("{\"a\": 1, \"a\": 2}")]
        [TestCase("[1, ]")]
        [TestCase("[1] 2")]
        [TestCase("\"open")]
        [TestCase("nope")]
        public void RejectsBrokenFiles(string text) =>
            Assert.Throws<AIDataException>(() => JsonValue.Parse(text));

        [Test]
        public void ErrorsNameTheMissingValue()
        {
            var json = JsonValue.Parse("{\"brain\": {}}", "tuning");
            var error = Assert.Throws<AIDataException>(() => _ = json["brain"]["actThreshold"]);
            Assert.That(error.Message, Does.Contain("tuning.brain.actThreshold"));
        }

        [Test]
        public void IgnoresTheComputerLanguage()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                // German writes 0.5 as 0,5, which would corrupt a careless reader or writer.
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.That(JsonValue.Parse("[0.5]").Items[0].AsDouble(), Is.EqualTo(0.5));
                string written = GlyphTemplateFile.Write(SeedGlyphs.Create());
                Assert.That(GlyphTemplateFile.Parse(written), Has.Count.EqualTo(13));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
