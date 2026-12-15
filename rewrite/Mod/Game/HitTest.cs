using System;
using System.Collections.Generic;
using UnityEngine;

namespace HearthstoneAccess.Game
{
    // What a click on a button would land on, asked the game's own way (6 December 2026, player question: "Can there not
    // be a way to blanket the popups so slight changes don't matter"). The general readers (the popup reader, F5) find
    // buttons in the scene, but the scene also holds what's behind a popup: over the Heroic Brawl chest, F5 listed 68
    // things, most of them the brawl screen behind the chest. The game decides what a click hits with
    // PegUI.FindHitElement at the mouse position, and the mouse position is the mod's simulated mouse (first in the
    // game's input list, added with build 54's code). Moving it to a button's middle, asking, and putting it back, all in
    // one call, tells whether a sighted player could click that button now or something is in front of it.
    // For now this is only logged (each F5 list, and the snapshot when keys get no answer), to see on real screens how
    // well it tells what's in front from what's behind before the general readers rely on it.
    internal static class HitTest
    {
        internal enum Result { Clickable, Covered, Unknown }

        // hit: what a click there would land on instead (Covered)
        internal static Result Check(PegUIElement element, Camera camera, out PegUIElement hit)
        {
            hit = null;
            if (element == null || !element.gameObject.activeInHierarchy)
            {
                return Result.Unknown;
            }
            var collider = element.GetComponent<Collider>();
            if (collider == null || !collider.enabled)
            {
                return Result.Unknown;
            }
            var cam = camera != null ? camera : CameraUtils.FindFirstByLayer(element.gameObject.layer);
            if (cam == null)
            {
                return Result.Unknown;
            }
            var p = cam.WorldToScreenPoint(collider.bounds.center);
            if (p.z <= 0f || p.x < 0f || p.y < 0f || p.x > UnityEngine.Screen.width || p.y > UnityEngine.Screen.height)
            {
                return Result.Unknown; // not on the screen
            }
            hit = HitAt(new Vector3(p.x, p.y, 0f), out bool asked);
            if (!asked || hit == null)
            {
                return Result.Unknown;
            }
            return hit == element ? Result.Clickable : Result.Covered;
        }

        // The game's own answer to "what would a click here land on" (asked: false when it couldn't be asked)
        private static PegUIElement HitAt(Vector3 point, out bool asked)
        {
            var pegUI = PegUI.Get();
            PegUIElement hit = null;
            asked = pegUI != null && AskAt(point, () => hit = pegUI.FindHitElement());
            return hit;
        }

        // Whether a minion or location dropped with the mouse at this screen point would go onto the board, asked the way
        // InputManager.DropHeldMinionLikeCard asks (8 December 2026, a tester couldn't play minions until they changed the
        // screen resolution): the board's hitbox (GameLayer.InvisibleHitBox2) through the main camera. The game's raycast
        // also fails off the screen and under anything with a higher hit priority. Null when it can't be asked.
        internal static bool? OverBattlefield(Vector3 point)
        {
            var input = UniversalInputManager.Get();
            var camera = Camera.main;
            if (input == null || camera == null)
            {
                return null;
            }
            try
            {
                bool over = false;
                if (!AskAt(point, () => over = input.GetInputHitInfo(camera, GameLayer.InvisibleHitBox2, out _)))
                {
                    return null;
                }
                return over;
            }
            catch (Exception e)
            {
                // Never in the way of the drop itself
                ModLog.Debug("couldn't ask whether the mouse is over the board: " + e.Message);
                return null;
            }
        }

        // Moves the simulated mouse to a screen point, asks the game, and puts the mouse back, all in one call. False when
        // it couldn't be asked: the game reads its mouse from the simulated one only when build 54's code added it to the
        // inputs, and UniversalInputManager keeps the position it read last (UpdateCachedValues reads it again)
        private static bool AskAt(Vector3 point, Action ask)
        {
            var input = UniversalInputManager.Get();
            if (input == null)
            {
                return false;
            }
            var mouse = AccessibleUnityInput.Get();
            var saved = mouse.GetMousePosition();
            try
            {
                mouse.SetMousePosition(point);
                if (InputCollection.GetMousePosition() != point)
                {
                    return false;
                }
                input.UpdateCachedValues();
                ask();
                return true;
            }
            finally
            {
                mouse.SetMousePosition(saved);
                input.UpdateCachedValues();
            }
        }

        // For the log: which buttons a click would reach now, and what's in front of the others (by object name, the
        // same in every language)
        internal static string Summary(List<PopupContent.Item> items, Camera camera)
        {
            int buttons = 0, clickable = 0, covered = 0, unknown = 0;
            var reached = new List<string>();
            var inFront = new Dictionary<string, int>();
            foreach (var item in items)
            {
                if (item.Element == null)
                {
                    continue;
                }
                if (++buttons > 150)
                {
                    break;
                }
                switch (Check(item.Element, camera, out var hit))
                {
                    case Result.Clickable:
                        clickable++;
                        if (reached.Count < 20)
                        {
                            reached.Add(item.Label);
                        }
                        break;
                    case Result.Covered:
                        covered++;
                        var name = hit.name;
                        inFront.TryGetValue(name, out var n);
                        inFront[name] = n + 1;
                        break;
                    default:
                        unknown++;
                        break;
                }
            }
            var fronts = new List<KeyValuePair<string, int>>(inFront);
            fronts.Sort((a, b) => b.Value.CompareTo(a.Value));
            var top = new List<string>();
            for (int i = 0; i < fronts.Count && i < 3; i++)
            {
                top.Add(fronts[i].Key + " " + fronts[i].Value);
            }
            return $"a click reaches {clickable} of {buttons} buttons ({string.Join("|", reached.ToArray())}); "
                + $"{covered} have something in front ({string.Join(", ", top.ToArray())}); {unknown} unknown";
        }
    }
}
