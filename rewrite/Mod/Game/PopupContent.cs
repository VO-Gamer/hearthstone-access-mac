using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HearthstoneAccess.Game
{
    // Reads any popup from what it shows on screen, not from its type (2 December 2026, the player: "build methods
    // that encompass parts of the game like this, and can adapt to the newer text, so it's not each popup having to
    // be coded in manually"). A popup is whatever it shows: its visible texts, its cards (an Actor with a card
    // definition: name, cost, stats, text, as the collection reads them) and its buttons (with the text on them), in
    // screen order, top to bottom and left to right. Nothing here knows any popup type or any English text, so new
    // popups and new wording read the same way. Used for game dialogs without a reader of their own (or whose reader
    // failed) and for popups outside the dialog manager that block the menus.
    internal static class PopupContent
    {
        internal enum Kind { Text, Card, Button }

        internal sealed class Item
        {
            public Kind Kind;
            public string Label;
            public PegUIElement Element;   // buttons, and cards that are clicked: pressed as the game's own click does
            public string ObjectName;      // buttons: their object names (language independent), to find the way out
            public bool Named;             // a button with nothing written on it, named after its object
            public Vector2 Screen;         // for the reading order
            public bool OnScreen;          // Screen is a real screen position (a camera was found)
            internal int Order;            // the order found in, so things at the same place don't swap between reads
        }

        internal static List<Item> Collect(GameObject root, Camera camera = null)
        {
            if (root == null || !root.activeInHierarchy)
            {
                return new List<Item>();
            }
            return CollectFrom(new List<GameObject> { root }, camera, false);
        }

        // Everything the game shows on the screen (F5, Screens/ScreenReview): the objects of every loaded scene and of
        // the scene kept between scenes (keptScene, found through one of its objects), keeping only what's on the
        // screen (Hearthstone hides much of its interface by moving it off the screen, not by switching it off)
        internal static List<Item> CollectScreen(UnityEngine.SceneManagement.Scene keptScene)
        {
            var scenes = new List<UnityEngine.SceneManagement.Scene>();
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                scenes.Add(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i));
            }
            scenes.Add(keptScene);
            var roots = new List<GameObject>();
            foreach (var scene in scenes)
            {
                if (!scene.IsValid())
                {
                    continue;
                }
                GameObject[] sceneRoots;
                try
                {
                    sceneRoots = scene.GetRootGameObjects();
                }
                catch (Exception)
                {
                    continue; // not loaded
                }
                foreach (var go in sceneRoots)
                {
                    if (go != null && go.activeInHierarchy && !roots.Contains(go))
                    {
                        roots.Add(go);
                    }
                }
            }
            return CollectFrom(roots, null, true);
        }

        // onScreenOnly: only what's inside the screen, in front of a camera that's on (and no button with nothing on it
        // that can't be seen: the click catchers behind every screen)
        private static List<Item> CollectFrom(List<GameObject> roots, Camera camera, bool onScreenOnly)
        {
            var items = new List<Item>();
            var claimed = new HashSet<Transform>();   // read already: cards, buttons and the texts on them
            var cardTexts = new HashSet<Transform>(); // printed on a card: read with the card, never as a button's words
            var cards = new Dictionary<Transform, Item>();
            var cardsByLabel = new Dictionary<string, Item>();

            // Cards: an actor showing a card definition, read whole (what's printed on the card is read with it)
            foreach (var actor in Components<Actor>(roots))
            {
                if (actor == null || !actor.isActiveAndEnabled)
                {
                    continue;
                }
                EntityDef def = null;
                try
                {
                    def = actor.IsShown() ? actor.GetEntityDef() : null;
                }
                catch (Exception)
                {
                    // No card here
                }
                if (def == null)
                {
                    continue;
                }
                Claim(actor.transform, claimed);
                foreach (var text in actor.GetComponentsInChildren<UberText>(true))
                {
                    cardTexts.Add(text.transform);
                }
                var label = CardText(def, actor);
                if (string.IsNullOrEmpty(label))
                {
                    continue;
                }
                var screen = ScreenPos(actor.transform, camera, out var onScreen, out var inView);
                if (onScreenOnly && !inView)
                {
                    continue;
                }
                if (!cardsByLabel.TryGetValue(label, out var card))
                {
                    card = new Item { Kind = Kind.Card, Label = label, Screen = screen, OnScreen = onScreen };
                    cardsByLabel[label] = card;
                    items.Add(card);
                }
                cards[actor.transform] = card;
            }

            // Buttons: every live game button (PegUIElement, UIBButton; a widget button, Clickable, clicks through the
            // PegUIElement on its own object, so it's found here too. Not through Clickable.GetOrCreatePegUIElement:
            // reading must not add anything to the popup)
            foreach (var element in Components<PegUIElement>(roots))
            {
                if (!IsPressable(element))
                {
                    continue;
                }
                var pos = ScreenPos(element.transform, camera, out var shown, out var buttonInView);
                if (onScreenOnly && !buttonInView)
                {
                    continue;
                }
                // Part of a card, or a tile holding just one card: Enter on the card presses it (a card picked by
                // clicking it)
                var card = CardFor(element, cards, cardTexts);
                if (card != null)
                {
                    if (card.Element == null)
                    {
                        card.Element = element;
                    }
                    continue;
                }
                if (claimed.Contains(element.transform))
                {
                    continue;
                }
                // One that holds other buttons (a click catcher behind the whole popup) has no words of its own: its
                // texts are the popup's, read as texts
                bool container = element.GetComponentsInChildren<PegUIElement>(false).Length > 1
                    || element.GetComponentsInChildren<Hearthstone.UI.Clickable>(false).Length > 1;
                var label = container ? null : ButtonText(element, claimed, cardTexts);
                var objectName = element.name + " " + (element.transform.parent != null ? element.transform.parent.name : "");
                bool named = false;
                if (string.IsNullOrEmpty(label))
                {
                    // A button with nothing written on it (an X, an arrow): named after its object, the only name it has
                    if (objectName.IndexOf("blocker", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue; // made to swallow clicks, not a button
                    }
                    if (onScreenOnly && !PopupWords.LooksLikeWayOut(objectName) && !AnyRendererVisible(element.transform))
                    {
                        continue; // nothing to see there: a click catcher
                    }
                    label = PopupWords.Humanize(PopupWords.IsGenericName(element.name) && element.transform.parent != null ? element.transform.parent.name : element.name);
                    named = true;
                }
                if (string.IsNullOrEmpty(label))
                {
                    continue;
                }
                items.Add(new Item { Kind = Kind.Button, Label = label, Element = element, ObjectName = objectName, Named = named, Screen = pos, OnScreen = shown });
            }

            // Texts: everything else written on the popup
            var seenTexts = new HashSet<string>();
            foreach (var text in Components<UberText>(roots))
            {
                if (!IsReadable(text) || IsClaimed(text.transform, claimed))
                {
                    continue;
                }
                var label = GameBinding.CleanText(GameBinding.ShownText(text));
                if (string.IsNullOrEmpty(label))
                {
                    continue;
                }
                var pos = ScreenPos(text.transform, camera, out var shown, out var textInView);
                if ((onScreenOnly && !textInView) || !seenTexts.Add(label))
                {
                    continue;
                }
                items.Add(new Item { Kind = Kind.Text, Label = label, Screen = pos, OnScreen = shown });
            }

            for (int i = 0; i < items.Count; i++)
            {
                items[i].Order = i;
            }
            SortByScreen(items);
            return items;
        }

        private static IEnumerable<T> Components<T>(List<GameObject> roots) where T : Component
        {
            foreach (var root in roots)
            {
                if (root == null)
                {
                    continue;
                }
                foreach (var component in root.GetComponentsInChildren<T>(false))
                {
                    if (component != null)
                    {
                        yield return component;
                    }
                }
            }
        }

        // A text that's showing: switched on, not hidden by the game, and not faded out
        private static bool IsReadable(UberText text)
        {
            if (text == null || !text.isActiveAndEnabled)
            {
                return false;
            }
            try
            {
                return !text.isHidden() && text.TextAlpha >= 0.05f;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static bool AnyRendererVisible(Transform t)
        {
            foreach (var renderer in t.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer != null && renderer.enabled && renderer.isVisible)
                {
                    return true;
                }
            }
            return false;
        }

        // A short fingerprint of what the popup shows, to notice when it changes
        internal static string Signature(List<Item> items)
        {
            var sb = new StringBuilder();
            foreach (var item in items)
            {
                sb.Append((int)item.Kind).Append(':').Append(item.Label).Append('|');
            }
            return sb.ToString();
        }

        // The button that closes a popup, without knowing its language: the only button there is, or one whose object
        // is named like a way out. Never one that looks like buying something.
        internal static Item FindWayOut(List<Item> items)
        {
            Item only = null;
            int buttons = 0;
            Item named = null;
            foreach (var item in items)
            {
                if (item.Kind != Kind.Button || PopupWords.LooksLikeBuying(item.ObjectName))
                {
                    continue;
                }
                buttons++;
                only = item;
                if (named == null && PopupWords.LooksLikeWayOut(item.ObjectName))
                {
                    named = item;
                }
            }
            return named ?? (buttons == 1 ? only : null);
        }

        // Whether a click in the middle of the screen could choose something instead of clicking the popup away: a
        // button with words on it, a card that's picked by clicking it, or anything that looks like buying, near the
        // middle (or somewhere unknown). The choice is then left to the player. A button named only after its object
        // (a click catcher behind the popup) is what a click away is meant to land on.
        internal static bool ChoiceNearCenter(List<Item> items)
        {
            float cx = UnityEngine.Screen.width / 2f, cy = UnityEngine.Screen.height / 2f;
            foreach (var item in items)
            {
                if (item.Element == null)
                {
                    continue;
                }
                bool choice = item.Kind == Kind.Card || PopupWords.LooksLikeBuying(item.ObjectName)
                    || (!item.Named && !PopupWords.LooksLikeWayOut(item.ObjectName));
                bool near = !item.OnScreen
                    || (Math.Abs(item.Screen.x - cx) < UnityEngine.Screen.width * 0.25f && Math.Abs(item.Screen.y - cy) < UnityEngine.Screen.height * 0.25f);
                if (choice && near)
                {
                    return true;
                }
            }
            return false;
        }

        // A button the general readers (the popup reader, the F5 list) list but never press: one that buys or spends.
        // Known by a price in real money on it, by its object's name (buy, purchase, craft...), or by being part of one of
        // the game's purchase screens, where only a way out (close, cancel, back) is pressed. Buying goes through those
        // screens' own readers, which never offer real money.
        internal static bool IsBuying(Item item)
        {
            if (item == null || item.Element == null)
            {
                return false;
            }
            if (PopupWords.LooksLikeMoney(item.Label) || PopupWords.LooksLikeSpending(item.ObjectName))
            {
                return true;
            }
            return !PopupWords.LooksLikeWayOut(item.ObjectName) && InPurchaseScreen(item.Element.transform);
        }

        // Whether something is part of a purchase screen, by the game's own class names (and the classes they're kinds
        // of), so new ones are known too: the old store popup and its prompts (Store, StoreSummary, StoreQuantityPrompt,
        // StorePurchaseAuth, StoreChallengePrompt...), the shop's product pages (...ProductPage, CurrencyConversionPage),
        // and the checkout (...Checkout..., ...Purchase...)
        private static bool InPurchaseScreen(Transform t)
        {
            try
            {
                for (int depth = 0; t != null && depth < 64; t = t.parent, depth++)
                {
                    foreach (var behaviour in t.GetComponents<MonoBehaviour>())
                    {
                        if (behaviour != null && IsPurchaseClass(behaviour.GetType()))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Debug("popup: checking for a purchase screen failed: " + e.Message);
            }
            return false;
        }

        private static bool IsPurchaseClass(Type type)
        {
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                var n = t.Name;
                if ((n.StartsWith("Store", StringComparison.Ordinal) && (n.Length == 5 || char.IsUpper(n[5])))
                    || n.EndsWith("ProductPage", StringComparison.Ordinal)
                    || n.IndexOf("Purchase", StringComparison.Ordinal) >= 0
                    || n.IndexOf("Checkout", StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        // Presses a button the way the game's own quick click does (PegUI.MouseInputUpdate: press, tap, release)
        internal static bool Press(Item item)
        {
            var element = item?.Element;
            if (element == null || !IsPressable(element) || IsBuying(item))
            {
                return false;
            }
            ModLog.Info($"popup: pressing {item.Label} ({element.name})");
            element.TriggerPress();
            element.TriggerTap();
            element.TriggerRelease();
            element.TriggerReleaseAll(true);
            return true;
        }

        private static bool IsPressable(PegUIElement element)
        {
            if (element == null || !element.isActiveAndEnabled || !element.gameObject.activeInHierarchy)
            {
                return false;
            }
            try
            {
                if (!element.IsEnabled())
                {
                    return false;
                }
            }
            catch (Exception)
            {
                return false;
            }
            // A game button is clicked through its collider: without a live one the mouse can't reach it either
            var collider = element.GetComponent<Collider>();
            return collider == null || collider.enabled;
        }

        // The card a button belongs to: the card it's part of, or the one card on a tile that has no words of its own
        private static Item CardFor(PegUIElement element, Dictionary<Transform, Item> cards, HashSet<Transform> cardTexts)
        {
            if (cards.Count == 0)
            {
                return null;
            }
            for (var p = element.transform; p != null; p = p.parent)
            {
                if (cards.TryGetValue(p, out var inside))
                {
                    return inside;
                }
            }
            Item only = null;
            foreach (var actor in element.GetComponentsInChildren<Actor>(false))
            {
                if (actor != null && cards.TryGetValue(actor.transform, out var card))
                {
                    if (only != null && only != card)
                    {
                        return null; // several cards: a list, not a card
                    }
                    only = card;
                }
            }
            if (only == null)
            {
                return null;
            }
            foreach (var text in element.GetComponentsInChildren<UberText>(false))
            {
                if (text != null && text.isActiveAndEnabled && !cardTexts.Contains(text.transform) && !string.IsNullOrEmpty(GameBinding.CleanText(GameBinding.ShownText(text))))
                {
                    return null; // words of its own: a button that shows a card
                }
            }
            return only;
        }

        private static string ButtonText(PegUIElement element, HashSet<Transform> claimed, HashSet<Transform> cardTexts)
        {
            string label = null;
            if (element is UIBButton button)
            {
                try
                {
                    label = GameBinding.CleanText(button.GetText());
                }
                catch (Exception)
                {
                    label = null;
                }
            }
            var texts = new List<string>();
            CollectTexts(element.transform, texts, claimed, cardTexts);
            // A widget button keeps its text beside its clickable part (Button > Clickable, Text): the parent's texts,
            // when the parent is just this button
            if (texts.Count == 0 && string.IsNullOrEmpty(label) && element.transform.parent != null
                && element.transform.parent.GetComponentsInChildren<PegUIElement>(false).Length <= 1
                && element.transform.parent.GetComponentsInChildren<Hearthstone.UI.Clickable>(false).Length <= 1)
            {
                CollectTexts(element.transform.parent, texts, claimed, cardTexts);
            }
            if (string.IsNullOrEmpty(label))
            {
                label = string.Join(" ", texts.ToArray());
            }
            Claim(element.transform, claimed);
            return label;
        }

        private static void CollectTexts(Transform under, List<string> texts, HashSet<Transform> claimed, HashSet<Transform> cardTexts)
        {
            foreach (var text in under.GetComponentsInChildren<UberText>(false))
            {
                if (!IsReadable(text) || cardTexts.Contains(text.transform))
                {
                    continue;
                }
                var t = GameBinding.CleanText(GameBinding.ShownText(text));
                if (!string.IsNullOrEmpty(t) && !texts.Contains(t))
                {
                    texts.Add(t);
                }
                claimed.Add(text.transform);
            }
        }

        private static void Claim(Transform t, HashSet<Transform> claimed)
        {
            claimed.Add(t);
            foreach (var text in t.GetComponentsInChildren<UberText>(true))
            {
                claimed.Add(text.transform);
            }
        }

        private static bool IsClaimed(Transform t, HashSet<Transform> claimed)
        {
            for (var p = t; p != null; p = p.parent)
            {
                if (claimed.Contains(p))
                {
                    return true;
                }
            }
            return false;
        }

        private static string CardText(EntityDef def, Actor actor)
        {
            try
            {
                var premium = TAG_PREMIUM.NORMAL;
                try
                {
                    premium = actor.GetPremium();
                }
                catch (Exception)
                {
                    // Normal
                }
                var lines = Accessibility.AccessibleCardUtils.GetLinesForNormalEntityDef(def, premium);
                return GameBinding.CleanText(Accessibility.AccessibleSpeechUtils.CombineLines(lines));
            }
            catch (Exception e)
            {
                ModLog.Debug("popup card text failed: " + e.Message);
                try
                {
                    return GameBinding.CleanText(def.GetName());
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        // Where something is on the screen (onScreen: a camera that's on shows its layer); inView: in front of that camera
        // and inside the screen
        private static Vector2 ScreenPos(Transform t, Camera camera, out bool onScreen, out bool inView)
        {
            onScreen = false;
            inView = false;
            try
            {
                var cam = camera != null ? camera : CameraUtils.FindFirstByLayer(t.gameObject.layer);
                if (cam != null)
                {
                    var p = cam.WorldToScreenPoint(t.position);
                    onScreen = true;
                    inView = p.z > 0f && p.x >= 0f && p.x <= UnityEngine.Screen.width && p.y >= 0f && p.y <= UnityEngine.Screen.height;
                    return new Vector2(p.x, p.y);
                }
            }
            catch (Exception)
            {
                // No camera for this layer
            }
            // The game's cameras look down on the table: up the screen is along z
            return new Vector2(t.position.x, t.position.z);
        }

        // Top to bottom; things on the same line left to right; things at the same place in the order found
        private static void SortByScreen(List<Item> items)
        {
            items.Sort((a, b) =>
            {
                int c = b.Screen.y.CompareTo(a.Screen.y);
                return c != 0 ? c : a.Order.CompareTo(b.Order);
            });
            float tolerance = Math.Max(4f, UnityEngine.Screen.height * 0.015f);
            int start = 0;
            for (int i = 1; i <= items.Count; i++)
            {
                if (i == items.Count || items[start].Screen.y - items[i].Screen.y > tolerance)
                {
                    if (i - start > 1)
                    {
                        var row = items.GetRange(start, i - start);
                        row.Sort((a, b) =>
                        {
                            int c = a.Screen.x.CompareTo(b.Screen.x);
                            return c != 0 ? c : a.Order.CompareTo(b.Order);
                        });
                        for (int j = 0; j < row.Count; j++)
                        {
                            items[start + j] = row[j];
                        }
                    }
                    start = i;
                }
            }
        }
    }
}
