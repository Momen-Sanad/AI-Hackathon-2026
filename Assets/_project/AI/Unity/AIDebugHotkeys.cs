using UnityEngine;
using UnityEngine.InputSystem;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The demo and debug keys. AITest has one of these. F1: show or hide minds. F2: forget everything. F3: print the
    /// lexicons. F4: export the learning curve. F5: spread the last word. F6: show or hide what villagers think
    /// the player knows. F7 belongs to <see cref="RecognizerBench"/>.
    /// F9: the AI Mind dashboard. F10: a pre-trained Meryt in the House of Life, and back at the well.
    /// F11: the next day. L: grain rations on time or late. F12: the village just before the strike.
    /// In the story only the keys that show something work. The others would change what the player did.
    /// Each of them is a button in the <see cref="BottomBar"/>, too.
    /// </summary>
    public sealed class AIDebugHotkeys : MonoBehaviour
    {
        private void Update()
        {
            if (Keyboard.current is not { } keys || AIWorld.Instance is not { } world)
                return;
            if (keys.f1Key.wasPressedThisFrame)
                Commands.Minds(world);
            if (keys.f3Key.wasPressedThisFrame)
                Commands.Print(world);
            if (keys.f4Key.wasPressedThisFrame)
                Commands.Curve();
            if (keys.f9Key.wasPressedThisFrame)
                Commands.Mind(world);
            if (keys.f6Key.wasPressedThisFrame)
                Commands.PlayerModel(world);
            if (world.Story.IsRunning || world.Story.IsStaying || world.Story.CoversGame)
                return;
            if (keys.f2Key.wasPressedThisFrame)
                world.ForgetEverything();
            if (keys.f5Key.wasPressedThisFrame)
                Commands.Share(world);
            if (keys.f11Key.wasPressedThisFrame)
                Commands.NextDay(world);
            if (keys.f12Key.wasPressedThisFrame)
                Commands.Strike(world);
            if (keys.lKey.wasPressedThisFrame && !DictionaryController.IsAnyOpen)
                Commands.LateWages(world);
            if (keys.f10Key.wasPressedThisFrame)
                Commands.PlaceDemo(world);
        }
    }
}
