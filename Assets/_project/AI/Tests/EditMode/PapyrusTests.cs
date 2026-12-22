using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public class PapyrusTests
    {
        private const string Signs = @"[{""file"":""water_2.png"",""input"":""water_2_input48.png"",""concept"":""water"",""gardiner"":""N35A"",
            ""manuscript"":""Kairo, Institut français d’archéologie orientale, 209"",
            ""date"":""Neues Reich, 20. Dynastie, Ramses III., Regierungsjahr 30, Monat 4, Jahreszeit šm.w, Tag 2"",
            ""source"":""https://aku-pal.uni-mainz.de/signs/34295"",""top3"":[[""X1"",0.578],[""N35A"",0.2],[""N5"",0.1]],""correct"":false}]";

        private static readonly (string, string)[] Labels = { ("N35A", "water"), ("X1", "bread"), ("O1", "house"), ("N5", "sun") };
        private static PapyrusSign Water => PapyrusSign.ParseAll(Signs)[0];
        private static PapyrusReading Says(params float[] values) => new(values, Labels, 0.9);

        [Test]
        public void TheCatalogueIsShownInEnglish()
        {
            Assert.AreEqual("water_2", Water.Id);
            Assert.AreEqual("Cairo, Institut français d’archéologie orientale, 209", Water.Manuscript);
            Assert.AreEqual("New Kingdom, 20th Dynasty, Ramesses III, year 30", Water.Date);
        }

        [Test]
        public void ARangeOfDatesKeepsBothEnds()
        {
            string range = Signs.Replace("Ramses III., Regierungsjahr 30, Monat 4, Jahreszeit šm.w, Tag 2", "Monat 2, Tag 6 – Neues Reich, 19. Dynastie, Monat 1");
            Assert.AreEqual("New Kingdom, 20th Dynasty to 19th Dynasty", PapyrusSign.ParseAll(range)[0].Date);
        }

        [Test]
        public void OnlyTheThreeLikeliestAreShown()
        {
            var reading = Says(0.1f, 0.6f, 0.05f, 0.25f);
            CollectionAssert.AreEqual(new[] { "bread", "sun", "water" }, reading.Top.Select(item => item.concept));
            Assert.IsFalse(reading.IsSure);
        }

        [TestCase(0.899f, false)]
        [TestCase(0.95f, true)]
        public void ItSpeaksOnlyAtNinetyPercent(float value, bool sure) =>
            Assert.AreEqual(sure, Says(value, 1 - value, 0, 0).IsSure);

        [Test]
        public void ASureAndRightReadingNeedsNoPlayer()
        {
            var session = new PapyrusSession(new[] { "house", "bread" });
            session.Show(Water, Says(0.99f, 0.01f, 0, 0));
            Assert.IsTrue(session.IsRead);
            Assert.AreEqual(1, session.ByMachine);
            CollectionAssert.Contains(session.Choices, "water");
        }

        [Test]
        public void ASureButWrongReadingIsNotCountedAsRead()
        {
            var session = new PapyrusSession(new[] { "house", "water" });
            session.Show(Water, Says(0.01f, 0.99f, 0, 0));
            Assert.IsTrue(session.IsRead);
            Assert.IsFalse(session.IsMachineRight);
            Assert.AreEqual(0, session.ByMachine);
        }

        [Test]
        public void ThePlayerCorrectsTheMachine()
        {
            var session = new PapyrusSession(new[] { "water", "bread" });
            session.Show(Water, Says(0.2f, 0.58f, 0.1f, 0.12f));
            Assert.IsFalse(session.IsRead);
            Assert.IsFalse(session.Choose("bread"));
            Assert.IsFalse(session.IsRead);
            Assert.IsTrue(session.Choose("water"));
            Assert.IsTrue(session.IsRead);
            Assert.AreEqual((0, 1), (session.ByMachine, session.ByPlayer));
        }

        [Test]
        public void ThreeWrongAnswersEndTheQuestionWithoutCounting()
        {
            var session = new PapyrusSession(new[] { "water", "bread" });
            session.Show(Water, Says(0.2f, 0.58f, 0.1f, 0.12f));
            for (int i = 0; i < 3; i++)
                Assert.IsFalse(session.Choose("bread"));
            Assert.IsTrue(session.IsRead);
            Assert.AreEqual(0, session.ByPlayer);
        }

        [TestCase("water")]
        [TestCase("bread")]
        public void WithoutARealChoiceNobodyIsAsked(string only)
        {
            var session = new PapyrusSession(new[] { only });
            session.Show(Water, Says(0.2f, 0.58f, 0.1f, 0.12f));
            Assert.IsTrue(session.IsRead);
        }

        [Test]
        public void TheSceneHasFiveSignsAndAsksAtNinetyPercent()
        {
            Assert.AreEqual(5, TestData.Tuning.Papyrus.Signs.Distinct().Count());
            Assert.AreEqual(0.9, TestData.Tuning.Papyrus.Sure);
        }
    }
}
