using System;
using System.IO;
using System.Linq;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Prepares the network for the papyrus scene once: it turns scribe_cnn_heldout.onnx in LocalData/AkuPal into a file
    /// that the game can load from that folder, and compares it with the results in signs.json, sign by sign.
    /// </summary>
    internal static class PapyrusModel
    {
        private const string Temporary = "Assets/PapyrusModelTemporary.onnx";
        private const double Tolerance = 0.006;

        [MenuItem("Thoth AI/Prepare the papyrus network")]
        public static void Run()
        {
            string network = Path.Combine(PapyrusReader.Folder, PapyrusReader.Network);
            try
            {
                File.Copy(Path.ChangeExtension(network, ".onnx"), Temporary, true);
                AssetDatabase.ImportAsset(Temporary, ImportAssetOptions.ForceSynchronousImport);
                ModelWriter.Save(network, ModelLoader.Load(AssetDatabase.LoadAssetAtPath<ModelAsset>(Temporary)));
            }
            finally
            {
                AssetDatabase.DeleteAsset(Temporary);
            }
            Compare();
        }

        private static void Compare()
        {
            double sure = AIData.LoadTuning().Papyrus.Sure;
            using var reader = PapyrusReader.Open(sure) ?? throw new InvalidOperationException("The papyrus network does not load.");
            string report = "";
            int same = 0, right = 0, sureSigns = 0, sureRight = 0;
            foreach (var sign in reader.Signs)
            {
                var reading = reader.Read(sign);
                bool matches = reading.Top.Zip(sign.Expected, (now, then) =>
                    now.gardiner == then.gardiner && Math.Abs(now.probability - then.probability) <= Tolerance).All(equal => equal);
                bool correct = reading.Top[0].gardiner == sign.Gardiner;
                same += matches ? 1 : 0;
                right += correct ? 1 : 0;
                sureSigns += reading.IsSure ? 1 : 0;
                sureRight += reading.IsSure && correct ? 1 : 0;
                report += $"{(matches ? "same" : "DIFFERENT")}  {sign.Id}: "
                    + string.Join(", ", reading.Top.Select(item => $"{item.gardiner} {100 * item.probability:0.0}%")) + "\n";
            }
            report += $"{same} of {reader.Signs.Count} the same as signs.json, {right} read right. Sure of {sureSigns}, right in {sureRight}.\n";
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/papyrus-model.txt", report);
            Debug.Log("[Papyrus] " + report);
            if (same != reader.Signs.Count)
                throw new InvalidOperationException("The network in Unity does not give the results of signs.json.");
        }
    }
}
