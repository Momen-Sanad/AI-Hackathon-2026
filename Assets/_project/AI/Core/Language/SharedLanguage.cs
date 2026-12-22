using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>The words the village has in common. A word counts when enough villagers are sure enough of it.</summary>
    public static class SharedLanguage
    {
        /// <summary>How sure a villager is of a word, with the sign they know it by best. 0 when they know no sign for it.</summary>
        public static double Belief(VillagerBrain villager, string concept) => villager.Lexicon.KnownGlyphs
            .Select(glyph => villager.Interpret(glyph, SceneContext.Empty)
                .First(belief => belief.Concept == concept).Probability)
            .DefaultIfEmpty(0).Max();

        public static IReadOnlyList<string> Words(SharedLanguageTuning tuning, IReadOnlyCollection<VillagerBrain> villagers,
            IEnumerable<string> concepts) => concepts.Where(concept =>
            villagers.Count(villager => Belief(villager, concept) >= tuning.Belief) >= tuning.Villagers).ToList();
    }
}
