using System.Collections;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>The start screen: the logo, the title and the button at several sizes, and the click that opens the village.</summary>
    internal static class MenuCheck
    {
        public static void Run() => Begin("menu", "Assets/Scenes/MainMenu.unity");

        public static IEnumerator Check()
        {
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            Require(menu, "the start screen is there");
            var logo = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).First(image => image.name == "Logo");
            var title = Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).First(text => text.transform.parent.name == "GameTitle");
            var button = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(item => item.name == "PlayButton");
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(2560, 1080), new Vector2Int(1024, 768), new Vector2Int(1600, 900) })
            {
                PlayModeWindow.SetCustomRenderingResolution((uint)size.x, (uint)size.y, "Thoth AI check");
                yield return Wait(1);
                yield return Picture($"{size.x}x{size.y}");
                var stone = Area(logo.rectTransform);
                Require(logo.sprite && stone.yMax <= Screen.height + 1 && stone.xMin >= 0 && stone.xMax <= Screen.width,
                    $"the stone is inside {Screen.width} by {Screen.height}: {stone}");
                title.ForceMeshUpdate();
                var letters = title.textInfo.characterInfo.Take(title.textInfo.characterCount).Where(letter => letter.isVisible);
                var low = title.transform.TransformPoint(new Vector3(0, letters.Min(letter => letter.bottomLeft.y)));
                var play = Area((RectTransform)button.transform);
                Require(low.y > play.yMax, $"the title is above the button: {low.y:0}, {play.yMax:0}");
            }
            yield return Point(Centre(button));
            yield return Wait(2);
            yield return Picture("hover");
            yield return Click(Centre(button));
            yield return Until(() => SceneManager.GetActiveScene().name == "EgyptianVillage", 20, "the button opens the village");
        }

        /// <summary>What is really on the screen. There is no village here, so Capture has no camera.</summary>
        private static IEnumerator Picture(string name)
        {
            ScreenCapture.CaptureScreenshot($"Logs/menu-{name}.png");
            yield return Wait(0.5f);
        }

        private static Rect Area(RectTransform part)
        {
            var corners = new Vector3[4];
            part.GetWorldCorners(corners);
            return new Rect(corners[0], corners[2] - corners[0]);
        }
    }
}
