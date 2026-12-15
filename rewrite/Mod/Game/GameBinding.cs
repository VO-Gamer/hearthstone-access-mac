using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using PegasusShared;

namespace HearthstoneAccess.Game
{
    // THE ONLY place that touches Hearthstone's own types (ARCHITECTURE.md section 9). A game update that renames
    // something is a fix here, and SelfTest checks every name below.
    //
    // Reads: one capture per refresh into a MatchSnapshot. Writes: the same public methods the game's own mouse
    // handling calls (InputManager.DoNetworkResponse for plays, targets and choices; DoEndTurnButton; the mulligan
    // button's handler; EndGameScreen.ContinueEvents; GameMgr.FindGame as the deck picker does).
    internal static class GameBinding
    {
        // ---------- Scene ----------

        // DeckPicker: the practice (ADVENTURE) and casual/ranked (TOURNAMENT) screens the game returns to after a match
        internal enum Scene { Unknown, Startup, Login, Hub, DeckPicker, Gameplay, Other }

        internal static Scene CurrentScene()
        {
            var mgr = SceneMgr.Get();
            if (mgr == null)
            {
                return Scene.Startup;
            }
            switch (mgr.GetMode())
            {
                case SceneMgr.Mode.STARTUP: return Scene.Startup;
                case SceneMgr.Mode.LOGIN: return Scene.Login;
                case SceneMgr.Mode.HUB: return Scene.Hub;
                case SceneMgr.Mode.ADVENTURE: return Scene.DeckPicker;
                case SceneMgr.Mode.TOURNAMENT: return Scene.DeckPicker;
                case SceneMgr.Mode.GAMEPLAY: return Scene.Gameplay;
                case SceneMgr.Mode.INVALID: return Scene.Unknown;
                default: return Scene.Other;
            }
        }

        internal static string SceneName()
        {
            try
            {
                return SceneMgr.Get()?.GetMode().ToString() ?? "none";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        internal static bool IsTransitioning()
        {
            var mgr = SceneMgr.Get();
            return mgr != null && mgr.IsTransitioning();
        }

        internal static bool IsTextInputActive()
        {
            try
            {
                return UniversalInputManager.Get()?.IsTextInputActive() ?? false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool IsDialogShowing()
        {
            try
            {
                return DialogManager.Get() != null && DialogManager.Get().ShowingDialog();
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---------- Dialogs (DialogManager's current dialog; alert popups carry their text and buttons as data) ----------

        internal sealed class DialogInfo
        {
            public object Key;          // the dialog object, for identity
            public string TypeName;
            public bool IsAlert;
            public string Header;
            public string Body;
            public List<KeyValuePair<string, int>> Buttons = new List<KeyValuePair<string, int>>(); // label, AlertPopup.Response
            public UnityEngine.GameObject Root;   // what it shows (read by Game/PopupContent)
            public UnityEngine.Camera Camera;     // the camera it's drawn with, when known (for the reading order)
            public bool IsDialog = true;          // a DialogManager dialog; otherwise a popup found by SilentPopupWatch
        }

        internal static readonly FieldInfo s_currentDialog =
            typeof(DialogManager).GetField("m_currentDialog", BindingFlags.NonPublic | BindingFlags.Instance);

        internal static readonly MethodInfo s_alertButtonPress =
            Accessibility.ClassicGame.FindMethod(typeof(AlertPopup), "ButtonPress", 1);

        // Dialogs seen showing (IsShown true at least once)
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DialogBase, object> s_seenShown =
            new System.Runtime.CompilerServices.ConditionalWeakTable<DialogBase, object>();

        // Is the dialog on its way out (5 December 2026 review)? DialogBase.Hide clears IsShown while the dialog animates
        // away and DialogManager still has it as its current dialog, so a key then would press a closing dialog's button.
        // IsShown alone can't say that: five dialogs override Show without calling DialogBase.Show and are never "shown"
        // while on screen (RankedIntroPopup, RankedBonusStarsPopup, RewardTrackInfographic, SetRotationRotatedBoostersPopup,
        // DeckArchetypesIntroPopup, in 37.2). So a dialog counts as closing only once it has been seen showing.
        internal static bool IsClosing(DialogBase dialog)
        {
            if (dialog == null)
            {
                return false;
            }
            if (dialog.IsShown())
            {
                if (!s_seenShown.TryGetValue(dialog, out _))
                {
                    s_seenShown.Add(dialog, null);
                }
                return false;
            }
            return s_seenShown.TryGetValue(dialog, out _);
        }

        internal static DialogInfo CurrentDialog()
        {
            var mgr = DialogManager.Get();
            if (mgr == null || s_currentDialog == null)
            {
                return null;
            }
            var dialog = s_currentDialog.GetValue(mgr) as DialogBase;
            if (dialog == null)
            {
                return null;
            }
            var info = new DialogInfo { Key = dialog, TypeName = dialog.GetType().Name, Root = dialog.gameObject };
            var alert = dialog as AlertPopup;
            var popup = alert != null ? alert.GetInfo() : null;
            if (popup != null)
            {
                info.IsAlert = true;
                info.Header = CleanText(popup.m_headerText);
                info.Body = CleanText(popup.m_text);
                string ok = !string.IsNullOrEmpty(popup.m_okText) ? popup.m_okText : SafeGameString("GLOBAL_OKAY", "OK");
                string confirm = !string.IsNullOrEmpty(popup.m_confirmText) ? popup.m_confirmText : SafeGameString("GLOBAL_CONFIRM", "Confirm");
                string cancel = !string.IsNullOrEmpty(popup.m_cancelText) ? popup.m_cancelText : SafeGameString("GLOBAL_CANCEL", "Cancel");
                switch (popup.m_responseDisplay)
                {
                    case AlertPopup.ResponseDisplay.OK:
                        info.Buttons.Add(new KeyValuePair<string, int>(CleanText(ok), (int)AlertPopup.Response.OK));
                        break;
                    case AlertPopup.ResponseDisplay.CONFIRM:
                        info.Buttons.Add(new KeyValuePair<string, int>(CleanText(confirm), (int)AlertPopup.Response.CONFIRM));
                        break;
                    case AlertPopup.ResponseDisplay.CANCEL:
                        info.Buttons.Add(new KeyValuePair<string, int>(CleanText(cancel), (int)AlertPopup.Response.CANCEL));
                        break;
                    case AlertPopup.ResponseDisplay.CONFIRM_CANCEL:
                        info.Buttons.Add(new KeyValuePair<string, int>(CleanText(confirm), (int)AlertPopup.Response.CONFIRM));
                        info.Buttons.Add(new KeyValuePair<string, int>(CleanText(cancel), (int)AlertPopup.Response.CANCEL));
                        break;
                }
            }
            return info;
        }

        private static string SafeGameString(string key, string fallback)
        {
            try
            {
                var s = GameStrings.Get(key);
                return string.IsNullOrEmpty(s) || s == key ? fallback : s;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        // Presses an alert button the way clicking it does (the popup's own ButtonPress: callback, then hide)
        internal static bool PressAlertButton(object key, int response)
        {
            var alert = key as AlertPopup;
            if (alert == null || s_alertButtonPress == null)
            {
                return false;
            }
            s_alertButtonPress.Invoke(alert, new object[] { (AlertPopup.Response)response });
            return true;
        }

        // Back on any other dialog: the game's own GoBack (what Escape does); if the dialog ignores it (some event
        // popups do), it's hidden directly so it can't trap the player
        internal static void DialogGoBack()
        {
            var dialog = DialogManager.Get() != null && s_currentDialog != null ? s_currentDialog.GetValue(DialogManager.Get()) as DialogBase : null;
            DialogManager.Get()?.GoBack();
            if (dialog != null && IsDialogStillOpen(dialog))
            {
                ModLog.Info("dialog ignored go back; hiding it");
                dialog.Hide();
            }
        }

        // A popup outside the dialog manager that holds the menus with nothing reading it (SilentPopupWatch found it
        // on the game's popup stack), read from what it shows
        internal static DialogInfo CurrentUnreadPopup()
        {
            var root = Accessibility.SilentPopupWatch.Unread(out var camera);
            if (root == null)
            {
                return null;
            }
            return new DialogInfo { Key = root, TypeName = root.name, Root = root, Camera = camera, IsDialog = false };
        }

        internal static bool IsDialogStillOpen(object key)
        {
            if (key is UnityEngine.GameObject popup)
            {
                return Accessibility.SilentPopupWatch.IsUnread(popup);
            }
            var mgr = DialogManager.Get();
            return mgr != null && s_currentDialog != null && ReferenceEquals(s_currentDialog.GetValue(mgr), key);
        }

        internal static string GameVersion()
        {
            try
            {
                return UnityEngine.Application.version;
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        // ---------- Match capture ----------

        internal static bool InMatch()
        {
            var gs = GameState.Get();
            return gs != null && gs.GetFriendlySidePlayer() != null && gs.GetOpposingSidePlayer() != null;
        }

        internal static MatchSnapshot CaptureMatch(float now)
        {
            var gs = GameState.Get();
            if (gs == null)
            {
                return null;
            }
            var me = gs.GetFriendlySidePlayer();
            var them = gs.GetOpposingSidePlayer();
            if (me == null || them == null)
            {
                return null;
            }

            var snap = new MatchSnapshot { Time = now };
            snap.Turn = gs.GetTurn();
            snap.MyTurn = gs.IsFriendlySidePlayerTurn();
            if (me.HasTag(GAME_TAG.FIRST_PLAYER) || them.HasTag(GAME_TAG.FIRST_PLAYER))
            {
                snap.FriendlyGoesFirst = me.HasTag(GAME_TAG.FIRST_PLAYER);
            }

            // What the server says the player can do now
            var options = gs.GetOptionsPacket();
            var valid = new HashSet<int>();
            if (options != null && options.List != null)
            {
                foreach (var option in options.List)
                {
                    if (option.Type == Network.Options.Option.OptionType.END_TURN || option.Type == Network.Options.Option.OptionType.PASS)
                    {
                        snap.EndTurnAvailable = true;
                    }
                    else if (option.Type == Network.Options.Option.OptionType.POWER && option.Main != null && option.Main.PlayErrorInfo.IsValid())
                    {
                        valid.Add(option.Main.ID);
                    }
                }
            }

            var responseMode = gs.GetResponseMode();
            var targets = new HashSet<int>();
            if (responseMode == GameState.ResponseMode.OPTION_TARGET || responseMode == GameState.ResponseMode.OPTION_REVERSE_TARGET)
            {
                var sub = gs.GetSelectedNetworkSubOption();
                if (sub != null)
                {
                    snap.TargetSourceId = sub.ID;
                    if (sub.Targets != null)
                    {
                        foreach (var t in sub.Targets)
                        {
                            if (t.PlayErrorInfo == null || t.PlayErrorInfo.IsValid())
                            {
                                targets.Add(t.ID);
                            }
                        }
                    }
                }
            }

            var choiceIds = new HashSet<int>();
            var orderedChoiceIds = new List<int>();
            var choices = gs.GetFriendlyEntityChoices();
            if (responseMode == GameState.ResponseMode.CHOICE && choices != null)
            {
                snap.ChoiceMin = choices.CountMin;
                snap.ChoiceMax = choices.CountMax;
                snap.ChoiceIsMulligan = choices.ChoiceType == CHOICE_TYPE.MULLIGAN;
                snap.ChoiceSourceId = choices.Source;
                foreach (var id in choices.Entities)
                {
                    if (choiceIds.Add(id))
                    {
                        orderedChoiceIds.Add(id);
                    }
                }
            }
            var subOptionIds = new List<int>();
            if (responseMode == GameState.ResponseMode.SUB_OPTION)
            {
                var opt = gs.GetSelectedNetworkOption();
                if (opt != null && opt.Subs != null)
                {
                    snap.ChoiceSourceId = opt.Main.ID;
                    foreach (var sub in opt.Subs)
                    {
                        if (sub.PlayErrorInfo.IsValid())
                        {
                            subOptionIds.Add(sub.ID);
                        }
                    }
                }
            }

            CaptureSide(gs, me, snap.Me, true, snap, valid, targets, choiceIds);
            CaptureSide(gs, them, snap.Them, false, snap, valid, targets, choiceIds);

            foreach (var id in orderedChoiceIds)
            {
                var info = snap.Get(id) ?? Capture(gs.GetEntity(id), snap, valid, targets, choiceIds);
                if (info != null)
                {
                    snap.Choices.Add(info);
                }
            }
            foreach (var id in subOptionIds)
            {
                var info = snap.Get(id) ?? Capture(gs.GetEntity(id), snap, valid, targets, choiceIds);
                if (info != null)
                {
                    info.IsChoice = true;
                    snap.Choices.Add(info);
                }
            }

            var game = gs.GetGameEntity();
            if (game != null)
            {
                snap.ProposedAttacker = game.GetTag(GAME_TAG.PROPOSED_ATTACKER);
                snap.ProposedDefender = game.GetTag(GAME_TAG.PROPOSED_DEFENDER);
            }

            if (gs.IsGameOver())
            {
                snap.Mode = Mode.GameOver;
                switch ((TAG_PLAYSTATE)me.GetTag(GAME_TAG.PLAYSTATE))
                {
                    case TAG_PLAYSTATE.WON: snap.Result = "won"; break;
                    case TAG_PLAYSTATE.LOST: case TAG_PLAYSTATE.CONCEDED: snap.Result = "lost"; break;
                    case TAG_PLAYSTATE.TIED: snap.Result = "tied"; break;
                    default: snap.Result = "over"; break;
                }
            }
            else if (snap.ChoiceIsMulligan || gs.IsMulliganPhase())
            {
                snap.Mode = Mode.Mulligan;
                snap.MulliganWaitingForInput = snap.ChoiceIsMulligan && responseMode == GameState.ResponseMode.CHOICE;
            }
            else
            {
                switch (responseMode)
                {
                    case GameState.ResponseMode.OPTION: snap.Mode = Mode.Main; break;
                    case GameState.ResponseMode.OPTION_TARGET:
                    case GameState.ResponseMode.OPTION_REVERSE_TARGET: snap.Mode = Mode.Target; break;
                    case GameState.ResponseMode.SUB_OPTION: snap.Mode = Mode.SubOption; break;
                    case GameState.ResponseMode.CHOICE: snap.Mode = Mode.Choice; break;
                    default: snap.Mode = Mode.Waiting; break;
                }
            }
            snap.HasValidPlays = valid.Count > 0;

            snap.Signature = snap.CalculateSignature();
            return snap;
        }

        private static void CaptureSide(GameState gs, Player player, PlayerInfo info, bool friendly, MatchSnapshot snap,
            HashSet<int> valid, HashSet<int> targets, HashSet<int> choices)
        {
            info.Name = SafeName(player);
            info.Mana = player.GetNumAvailableResources();
            info.MaxMana = player.GetTag(GAME_TAG.RESOURCES);
            info.Overloaded = player.GetTag(GAME_TAG.OVERLOAD_LOCKED);
            info.Corpses = player.GetNumAvailableCorpses();

            var deck = player.GetDeckZone();
            info.DeckCount = deck != null ? deck.GetCardCount() : 0;
            if (deck != null)
            {
                foreach (var card in deck.GetCards())
                {
                    var de = card != null ? card.GetEntity() : null;
                    if (de != null)
                    {
                        info.DeckIds.Add(de.GetEntityId());
                    }
                }
            }
            var hand = player.GetHandZone();
            info.HandCount = hand != null ? hand.GetCardCount() : 0;

            info.Hero = Capture(player.GetHero(), snap, valid, targets, choices);
            info.HeroPower = Capture(player.GetHeroPower(), snap, valid, targets, choices);
            var weaponCard = player.GetWeaponCard();
            info.Weapon = weaponCard != null ? Capture(weaponCard.GetEntity(), snap, valid, targets, choices) : null;

            AddCards(hand, info.Hand, snap, valid, targets, choices);
            foreach (var c in info.Hand)
            {
                info.HandIds.Add(c.Id);
            }
            AddCards(player.GetBattlefieldZone(), info.Board, snap, valid, targets, choices);
            AddCards(player.GetSecretZone(), info.Secrets, snap, valid, targets, choices);
        }

        private static void AddCards(Zone zone, List<CardInfo> list, MatchSnapshot snap, HashSet<int> valid, HashSet<int> targets, HashSet<int> choices)
        {
            if (zone == null)
            {
                return;
            }
            foreach (var card in zone.GetCards())
            {
                if (card == null)
                {
                    continue;
                }
                var info = Capture(card.GetEntity(), snap, valid, targets, choices);
                if (info != null)
                {
                    list.Add(info);
                }
            }
        }

        private static CardInfo Capture(Entity e, MatchSnapshot snap, HashSet<int> valid, HashSet<int> targets, HashSet<int> choices)
        {
            if (e == null)
            {
                return null;
            }
            int id = e.GetEntityId();
            if (snap.ById.TryGetValue(id, out var existing))
            {
                return existing;
            }
            var gs = GameState.Get();
            var c = new CardInfo
            {
                Id = id,
                CardId = e.GetCardId() ?? "",
                Friendly = e.IsControlledByFriendlySidePlayer(),
                ZoneTag = (int)e.GetZone(),
                Position = e.GetZonePosition(),
                Revealed = !e.IsHidden() && !string.IsNullOrEmpty(e.GetCardId()),
            };
            c.Name = c.Revealed ? SafeName(e) : "";
            try
            {
                c.ClassName = GameStrings.GetClassName(e.GetClass());
            }
            catch (Exception)
            {
                c.ClassName = null;
            }
            if (e.IsMinion()) c.Kind = CardKind.Minion;
            else if (e.IsHeroPower()) c.Kind = CardKind.HeroPower;
            else if (e.IsHero()) c.Kind = CardKind.Hero;
            else if (e.IsWeapon()) c.Kind = CardKind.Weapon;
            else if (e.IsLocation()) c.Kind = CardKind.Location;
            else if (e.IsSecret()) c.Kind = CardKind.Secret;
            else if (e.IsSpell()) c.Kind = CardKind.Spell;
            c.Area = AreaOf(e, c.Kind);
            if (c.Revealed)
            {
                c.Cost = e.GetCost();
                c.Atk = e.GetATK();
                c.MaxHealth = e.GetHealth();
                c.Health = e.GetCurrentHealth();
                c.Armor = e.GetArmor();
                if (c.Kind == CardKind.Weapon)
                {
                    c.Durability = e.GetCurrentHealth(); // weapons keep durability in health and damage
                }
                else if (c.Kind == CardKind.Location)
                {
                    c.Durability = e.GetCurrentHealth();
                }
                c.Taunt = e.HasTaunt();
                c.DivineShield = e.HasDivineShield();
                c.Stealth = e.IsStealthed();
                c.Frozen = e.IsFrozen();
                c.Windfury = e.HasWindfury();
                c.Rush = e.HasRush();
                c.Charge = e.HasCharge();
                c.Poisonous = e.IsPoisonous();
                c.Venomous = e.IsVenomous();
                c.Lifesteal = e.HasLifesteal();
                c.Reborn = e.HasReborn();
                c.Immune = e.IsImmune();
                c.Dormant = e.IsDormant();
                c.Silenced = e.IsSilenced();
                c.Exhausted = e.IsExhausted();
                c.Asleep = e.IsAsleep();
                c.AttacksThisTurn = e.GetNumAttacksThisTurn();
                c.Attacking = e.GetTag(GAME_TAG.ATTACKING) != 0;
                c.Defending = e.GetTag(GAME_TAG.DEFENDING) != 0;
            }
            c.CanAct = valid.Contains(id);
            c.IsTarget = targets.Contains(id);
            c.IsChoice = choices.Contains(id);
            c.Chosen = gs != null && gs.IsChosenEntity(e);
            snap.ById[id] = c;
            return c;
        }

        // One entity on its own (for the narrator: where did something that left the board go?)
        internal static CardInfo CaptureOne(int entityId)
        {
            var e = GameState.Get()?.GetEntity(entityId);
            if (e == null)
            {
                return null;
            }
            var tmp = new MatchSnapshot();
            var none = new HashSet<int>();
            return Capture(e, tmp, none, none, none);
        }

        private static Area AreaOf(Entity e, CardKind kind)
        {
            switch (e.GetZone())
            {
                case TAG_ZONE.HAND: return Area.Hand;
                case TAG_ZONE.DECK: return Area.Deck;
                case TAG_ZONE.GRAVEYARD: return Area.Graveyard;
                case TAG_ZONE.SECRET: return Area.Secrets;
                case TAG_ZONE.PLAY:
                    switch (kind)
                    {
                        case CardKind.Hero: return Area.Hero;
                        case CardKind.HeroPower: return Area.HeroPower;
                        case CardKind.Weapon: return Area.Weapon;
                        case CardKind.Minion: case CardKind.Location: return Area.Board;
                        default: return Area.Other;
                    }
                default: return Area.Other;
            }
        }

        private static string SafeName(Entity e)
        {
            try
            {
                var name = e.GetName();
                return string.IsNullOrEmpty(name) ? e.GetCardId() : name;
            }
            catch (Exception)
            {
                return e.GetCardId() ?? "?";
            }
        }

        // ---------- On-demand card details (not part of the per-frame snapshot) ----------

        private static readonly Regex s_tags = new Regex("<[^>]*>");
        private static readonly Regex s_spaces = new Regex(@"\s+");

        internal static string CardText(int entityId)
        {
            try
            {
                var e = GameState.Get()?.GetEntity(entityId);
                if (e == null || e.IsHidden())
                {
                    return "";
                }
                return CleanText(e.GetCardTextInHand());
            }
            catch (Exception ex)
            {
                ModLog.Debug("CardText failed for " + entityId + ": " + ex.Message);
                return "";
            }
        }

        // What a game text shows: a widget's text holds a game string's name (GLUE_HEROIC_BRAWL_RULES_TITLE) that the
        // game looks up as it draws it (UberText.GameStringLookup), as UIBButton.GetText does
        internal static string ShownText(UberText text)
        {
            if (text == null)
            {
                return "";
            }
            string raw = text.Text;
            try
            {
                if (!string.IsNullOrEmpty(raw) && text.GameStringLookup)
                {
                    return GameStrings.Get(raw.Trim());
                }
            }
            catch (Exception)
            {
                // The raw text, then
            }
            return raw ?? "";
        }

        // The game's error text, or null when it has nothing left to say once cleaned (an Unavailable reason must be null
        // or words: an empty one blocks the action without saying why)
        private static string CleanTextOrNull(string text)
        {
            var clean = CleanText(text);
            return clean.Length == 0 ? null : clean;
        }

        internal static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            // "_" is Hearthstone's non-breaking space ("copy of_a random minion")
            text = text.Replace("[x]", "").Replace("\n", " ").Replace("\r", " ").Replace('_', ' ');
            text = s_tags.Replace(text, "");
            return s_spaces.Replace(text, " ").Trim();
        }

        // The message the game itself would show for why an entity can't act (PlayErrors), or null
        internal static string PlayErrorText(int entityId)
        {
            try
            {
                var gs = GameState.Get();
                var e = gs?.GetEntity(entityId);
                if (e == null)
                {
                    return null;
                }
                var type = gs.GetErrorType(e);
                if (type == PlayErrors.ErrorType.NONE)
                {
                    return null;
                }
                var param = gs.GetErrorParam(e);
                var text = ErrorDescription(type, param, e, null);
                return CleanTextOrNull(text);
            }
            catch (Exception ex)
            {
                ModLog.Debug("PlayErrorText failed: " + ex.Message);
                return null;
            }
        }

        internal static string TargetErrorText(int targetId)
        {
            try
            {
                var gs = GameState.Get();
                var sub = gs?.GetSelectedNetworkSubOption();
                if (sub == null)
                {
                    return null;
                }
                var type = sub.GetErrorForTarget(targetId);
                if (type == PlayErrors.ErrorType.NONE)
                {
                    return null;
                }
                var text = ErrorDescription(type, null, gs.GetEntity(sub.ID), gs.GetEntity(targetId));
                return CleanTextOrNull(text);
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static readonly MethodInfo s_errorDescription =
            Accessibility.ClassicGame.FindMethod(typeof(PlayErrors), "GetErrorDescription", 4);

        private static string ErrorDescription(PlayErrors.ErrorType type, int? param, Entity source, Entity target)
        {
            if (s_errorDescription == null)
            {
                return null;
            }
            return s_errorDescription.Invoke(null, new object[] { type, param, source, target }) as string;
        }

        // ---------- Match actions ----------

        internal static bool InputAllowed()
        {
            var input = InputManager.Get();
            return input != null && input.PermitDecisionMakingInput();
        }

        // Plays, attacks with, uses, targets or chooses the entity, through the game's own click handling.
        internal static bool Respond(int entityId)
        {
            var gs = GameState.Get();
            var e = gs?.GetEntity(entityId);
            var input = InputManager.Get();
            if (e == null || input == null)
            {
                return false;
            }
            return input.DoNetworkResponse(e);
        }

        // Plays a minion or location from hand at a board slot (0 = leftmost), as dropping it there would
        internal static bool PlayAtSlot(int entityId, int slot)
        {
            var gs = GameState.Get();
            var e = gs?.GetEntity(entityId);
            var input = InputManager.Get();
            if (e == null || input == null)
            {
                return false;
            }
            var zone = input.GetControllersPlayZone(e);
            int position = zone != null ? ZoneMgr.Get().PredictZonePosition(e, zone, slot) : slot + 1;
            gs.SetSelectedOptionPosition(position);
            bool ok = input.DoNetworkResponse(e);
            if (!ok)
            {
                gs.SetSelectedOptionPosition(0);
            }
            return ok;
        }

        internal static bool CancelTargeting()
        {
            var input = InputManager.Get();
            if (input == null)
            {
                return false;
            }
            var gs = GameState.Get();
            if (gs != null && gs.IsInSubOptionMode())
            {
                return input.CancelSubOptionMode();
            }
            return input.CancelTargetMode();
        }

        internal static void EndTurn()
        {
            InputManager.Get()?.DoEndTurnButton();
        }

        internal static void ConfirmChoices()
        {
            GameState.Get()?.SendChoices();
        }

        internal static int ChosenCount()
        {
            return GameState.Get()?.GetChosenEntities()?.Count ?? 0;
        }

        // Mulligan: the game's own toggle for a starting card, and its confirm button handler
        internal static bool ToggleMulligan(int entityId)
        {
            var mm = MulliganManager.Get();
            var e = GameState.Get()?.GetEntity(entityId);
            if (mm == null || e == null || e.GetCard() == null)
            {
                return false;
            }
            mm.ToggleHoldState(e.GetCard());
            return true;
        }

        internal static readonly MethodInfo s_mulliganConfirm =
            Accessibility.ClassicGame.FindMethod(typeof(MulliganManager), "OnMulliganButtonReleased", 1);

        internal static bool ConfirmMulligan()
        {
            var mm = MulliganManager.Get();
            if (mm == null || s_mulliganConfirm == null)
            {
                return false;
            }
            s_mulliganConfirm.Invoke(mm, new object[] { null });
            return true;
        }

        internal static bool MulliganButtonReady()
        {
            var mm = MulliganManager.Get();
            if (mm == null)
            {
                return false;
            }
            var button = mm.GetMulliganButton();
            return button != null && button.activeInHierarchy;
        }

        // ---------- End of game ----------

        internal static bool EndScreenShowing()
        {
            return EndGameScreen.Get() != null;
        }

        internal static bool ContinueEndScreen()
        {
            var screen = EndGameScreen.Get();
            if (screen == null)
            {
                return false;
            }
            if (screen.IsPlayingBlockingAnim())
            {
                return false;
            }
            screen.ContinueEvents();
            return true;
        }

        // ---------- Starting a game (as the deck picker does) ----------

        internal sealed class DeckInfo
        {
            public long Id;
            public string Name;
            public string HeroClass;
            public bool Standard;
            public int Cards;
            public bool Valid;
        }

        internal static List<DeckInfo> Decks()
        {
            var result = new List<DeckInfo>();
            var cm = CollectionManager.Get();
            if (cm == null)
            {
                return result;
            }
            foreach (var deck in cm.GetDecks(DeckType.NORMAL_DECK))
            {
                if (deck == null)
                {
                    continue;
                }
                var info = new DeckInfo
                {
                    Id = deck.ID,
                    Name = deck.Name,
                    Standard = deck.FormatType == FormatType.FT_STANDARD,
                    Cards = deck.GetTotalCardCount(),
                };
                try
                {
                    info.HeroClass = GameStrings.GetClassName(deck.GetClass());
                }
                catch (Exception)
                {
                    info.HeroClass = "";
                }
                try
                {
                    info.Valid = deck.GetTotalInvalidCardCount(deck.FormatType) == 0 && info.Cards >= 30;
                }
                catch (Exception)
                {
                    info.Valid = info.Cards >= 30;
                }
                result.Add(info);
            }
            return result;
        }

        internal enum PlayMode { Casual, PracticeExpert }

        internal static void FindGame(PlayMode mode, DeckInfo deck)
        {
            var mgr = GameMgr.Get();
            switch (mode)
            {
                case PlayMode.Casual:
                    mgr.FindGame(GameType.GT_CASUAL, deck.Standard ? FormatType.FT_STANDARD : FormatType.FT_WILD, (int)ScenarioDbId.MULTIPLAYER_1v1, 0, deck.Id, null, null, false, null, null, 0L);
                    break;
                case PlayMode.PracticeExpert:
                    mgr.FindGame(GameType.GT_VS_AI, FormatType.FT_WILD, (int)ScenarioDbId.PRACTICE_EXPERT_MAGE, 0, deck.Id, null, null, false, null, null, 0L);
                    break;
            }
        }

        internal static bool IsFindingGame()
        {
            return GameMgr.Get()?.IsFindingGame() ?? false;
        }

        internal static void CancelFindGame()
        {
            GameMgr.Get()?.CancelFindGame();
        }
    }
}
