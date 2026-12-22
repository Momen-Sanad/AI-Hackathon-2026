using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.InferenceEngine;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The CNN for the papyrus scene: it reads the handwriting of ancient scribes, on the CPU, and never the player's
    /// drawings. The network and the signs lie in LocalData/AkuPal beside the project or the game. That folder is not in
    /// git, because every picture from AKU-PAL has its own licence.
    /// </summary>
    internal sealed class PapyrusReader : IDisposable
    {
        private const int Size = 48;
        /// <summary>It never saw the manuscripts of these signs.</summary>
        internal const string Network = "scribe_cnn_heldout.sentis";

        private readonly Worker worker;
        private readonly double sure;
        private readonly List<Texture2D> pictures = new();

        internal static string Folder => Path.Combine(Application.dataPath, "..", "LocalData", "AkuPal");

        public IReadOnlyList<PapyrusSign> Signs { get; }
        public IReadOnlyList<(string gardiner, string concept)> Labels { get; }

        private PapyrusReader(double sure)
        {
            this.sure = sure;
            Signs = PapyrusSign.ParseAll(File.ReadAllText(Path.Combine(Folder, "signs.json")));
            Labels = PapyrusReading.ParseLabels(File.ReadAllText(Path.Combine(Folder, "labels.json")));
            worker = new Worker(ModelLoader.Load(Path.Combine(Folder, Network)), BackendType.CPU);
        }

        /// <summary>Null without the folder. A broken folder only costs the scene, never the story.</summary>
        public static PapyrusReader Open(double sure)
        {
            if (!File.Exists(Path.Combine(Folder, Network)))
                return null;
            try
            {
                return new PapyrusReader(sure);
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[Papyrus] The scene is left out: {error.Message}");
                return null;
            }
        }

        public PapyrusReading Read(PapyrusSign sign)
        {
            var picture = Load(sign.Input);
            if (picture.width != Size || picture.height != Size)
                throw new InvalidDataException($"{sign.Input} is {picture.width} by {picture.height}.");
            // Unity keeps the bottom row first and the network wants the top row first.
            var pixels = picture.GetPixels32();
            var ink = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                ink[y * Size + x] = pixels[(Size - 1 - y) * Size + x].r / 255f;
            using var input = new Tensor<float>(new TensorShape(1, 1, Size, Size), ink);
            worker.Schedule(input);
            return new PapyrusReading(((Tensor<float>)worker.PeekOutput()).DownloadToArray(), Labels, sure);
        }

        /// <summary>The picture for the player: black ink without paper.</summary>
        public Texture2D PictureOf(PapyrusSign sign) => Load(sign.Picture);

        private Texture2D Load(string file)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
            if (!texture.LoadImage(File.ReadAllBytes(Path.Combine(Folder, "signs", file))))
                throw new InvalidDataException($"{file} is not a picture.");
            pictures.Add(texture);
            return texture;
        }

        public void Dispose()
        {
            worker.Dispose();
            foreach (var picture in pictures)
                UnityEngine.Object.Destroy(picture);
        }
    }
}
