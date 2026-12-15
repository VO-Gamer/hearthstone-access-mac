using System;
using System.Collections.Generic;
using Accessibility;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Roadmap Phases 4 and 6: the main menu, the play menus and the other menus from the game's data, beside build 54's readers (Beside.Value:
    // each value build 54 reads from drawn text is compared with the same value from data, log only).
    //
    // What stays as it is, and why:
    // - Which main menu items show: build 54 lists an item when its box button is enabled. The game decides that in many
    //   places (the box's state, the new player's railroad, downloads, the shop, transitions) and its decision is the
    //   button's enabled flag, which a click obeys; mirroring all of it would break with any update. The maintainer's
    //   note keeps the list as it is ("unavailable" rows only where today's wording can't do the job).
    // - Game modes: build 54 already reads GameModeSceneDataModel.
    // - Button labels (the deck picker's Back and deck sharing): the buttons' own string keys.
    internal static class MenuData
    {
        private static object s_headerTray; // the deck picker whose header the game set last, and what it set
        private static string s_header;

        internal static void Register()
        {
            Hooks.Prefix("menu-packs-opened", (instance, args) =>
            {
                s_packsOpened = args.Length > 0 && args[0] is int n ? n : -1;
                return false;
            });
            Hooks.Prefix("menu-deck-picker-header", (instance, args) =>
            {
                s_headerTray = instance;
                s_header = args.Length > 0 ? args[0] as string : null;
                return false;
            });
        }

        // Box.UpdateUIState: no count while it waits for the server, otherwise the booster count as the button draws it
        // (PackOpeningButton.SetPackCount: nothing for none)
        internal static string PackCount()
        {
            var box = Box.Get();
            if (box == null)
            {
                return null;
            }
            if (box.Field<bool>("m_waitingForNetData"))
            {
                return "";
            }
            int packs = BoosterPackUtils.GetTotalBoosterCount();
            return packs <= 0 ? "" : GameStrings.Format("GLUE_PACK_OPENING_BOOSTER_COUNT", packs);
        }

        // Roadmap Phase 6, Tavern Brawl: TavernBrawlDisplay sets its chalkboard header to the mission's scenario name
        // (RefreshDataBasedUI) and the wins to TavernBrawlManager.GamesWon (UpdateRecordUI)
        internal static string BrawlName(TavernBrawlDisplay display)
        {
            var mission = display != null ? display.Field<TavernBrawlMission>("m_currentMission") : null;
            var record = mission != null ? GameDbf.Scenario.GetRecord(mission.missionId) : null;
            return record != null ? (string)record.Name : null;
        }

        internal static string BrawlWins() => TavernBrawlManager.Get()?.GamesWon.ToString();

        // Roadmap Phase 6, collection: CardInfoPane.UpdateContent's flavor text for the card the crafting view shows
        // (CraftingManager.GetShownCardInfo), with the notice it adds for a recently changed card
        internal static string CardFlavor()
        {
            if (!CraftingManager.Get().GetShownCardInfo(out var entityDef, out var premium, out var variant) || entityDef == null)
            {
                return null;
            }
            string flavor = GameUtils.IsSavedZilliaxVersion(entityDef) ? (string)GameDbf.GetIndex().GetCardRecord("TOY_330").FlavorText : entityDef.GetFlavorText();
            string text = "<color=#000000ff>" + flavor + "</color>";
            var value = CraftingManager.GetCardValue(entityDef.GetCardId(), premium, variant, out var record);
            if (value != null && value.IsOverrideActive() && CraftingUI.IsCraftingEventForCardActive(entityDef.GetCardId(), premium, variant, out _))
            {
                text += "\n\n";
                text += record == null || record.SellState != Assets.CardValue.SellState.PERMANENT_OVERRIDE_USE_CUSTOM_VALUE
                    ? GameStrings.Get("GLUE_COLLECTION_RECENTLY_NERFED")
                    : GameStrings.Get("GLUE_COLLECTION_PERMANENTLY_OVERRIDDEN_DISENCHANT");
            }
            return text;
        }

        // The value the screen shows when it's one of the values the game could have drawn there (a title that changes
        // when an opponent is found, a price shown as text or as a number); otherwise the first, to log the difference
        internal static string OneOf(string drawn, params string[] candidates)
        {
            foreach (var candidate in candidates)
            {
                if (candidate != null && PopupCompare.Normal(candidate) == PopupCompare.Normal(drawn))
                {
                    return candidate;
                }
            }
            return candidates.Length > 0 ? candidates[0] : null;
        }

        // Roadmap Phase 6, matchmaking: MatchingPopupDisplay's title (finding an opponent, or a worthy one found)
        internal static string MatchingTitle(TransitionPopup popup, string drawn)
        {
            if (!(popup is MatchingPopupDisplay matching))
            {
                return null;
            }
            return OneOf(drawn, MenuGameExtensions.Call(matching, "GetTitleTextBasedOnScenario") as string,
                MenuGameExtensions.Call(matching, "GetWorthyOpponentTextBasedOnScenario") as string);
        }

        // MatchingQueueTab.Update: the time in the queue, formatted with the tab's own strings
        internal static string QueueWaitTime(MatchingQueueTab tab)
        {
            var strings = tab != null ? tab.Field<TimeUtils.ElapsedStringSet>("m_timeStringSet") : null;
            return strings == null ? null : TimeUtils.GetElapsedTimeString(UnityEngine.Mathf.RoundToInt(tab.Field<float>("m_timeInQueue")), strings);
        }

        // Adventures: AdventureMissionDisplay.ShowBossFrame shows the boss's title and description from its cache
        internal static string BossText(AdventureMissionDisplay display, ScenarioDbId mission, string field)
        {
            var cache = display != null ? display.Field<object>("m_BossInfoCache") : null;
            if (cache == null || !(bool)(MenuGameExtensions.Call(cache, "ContainsKey", mission) ?? false))
            {
                return null;
            }
            return MenuGameExtensions.Call(cache, "get_Item", mission)?.Field<string>(field);
        }

        // AdventureClassChallenge.SetScenario: the chosen challenge's description, or its completed one once beaten
        internal static string ChallengeDescription(AdventureClassChallenge challenge)
        {
            var list = challenge != null ? challenge.Field<System.Collections.IList>("m_ClassChallenges") : null;
            var lookup = challenge != null ? challenge.Field<object>("m_ScenarioChallengeLookup") : null;
            if (list == null || lookup == null)
            {
                return null;
            }
            int scenario = challenge.Field<int>("m_SelectedScenario");
            if (!(bool)(MenuGameExtensions.Call(lookup, "ContainsKey", scenario) ?? false))
            {
                return null;
            }
            var index = (int)MenuGameExtensions.Call(lookup, "get_Item", scenario);
            var data = index >= 0 && index < list.Count ? list[index] : null;
            if (data == null)
            {
                return null;
            }
            return data.Field<bool>("defeated") ? data.Field<string>("completedDescription") : data.Field<string>("description");
        }

        // Quests (the quest log's tiles): QuestTile.SetupTile draws the achievement's name and description
        internal static string QuestName(QuestTile tile) => tile?.GetQuest()?.Name;

        internal static string QuestRequirement(QuestTile tile) => tile?.GetQuest()?.Description;

        // Collection: a deck box shows its deck's name (CollectionDeckBoxVisual.SetDeckName(deck.Name))
        internal static string DeckName(CollectionDeckBoxVisual box)
        {
            var deck = box != null ? CollectionManager.Get()?.GetDeck(box.GetDeckID()) : null;
            return deck?.Name;
        }

        // Card backs: the name and description in the card back's record (CardBackInfoManager, the collection's card backs)
        internal static string CardBackName(int? id) => id.HasValue ? (string)GameDbf.CardBack.GetRecord(id.Value)?.Name : null;

        internal static string CardBackDescription(int? id) => id.HasValue ? (string)GameDbf.CardBack.GetRecord(id.Value)?.Description : null;

        // A text drawn by a widget from its bound data: the same words among the titles and texts of the data models
        // bound under the widget (each widget's own DataContext, as the general dialog reader takes them); otherwise
        // the first title or text there, so the log shows what the data has
        internal static string FromWidgetData(UnityEngine.GameObject root, string drawn)
        {
            var words = WidgetWords(root);
            return words == null || words.Count == 0 ? null : OneOf(drawn, words.ToArray());
        }

        // The titles and texts of every data model bound under a widget (null when there's no widget)
        internal static List<string> WidgetWords(UnityEngine.GameObject root)
        {
            if (root == null)
            {
                return null;
            }
            var values = new List<KeyValuePair<string, object>>();
            var seen = new HashSet<Hearthstone.UI.IDataModel>();
            foreach (var template in root.GetComponentsInChildren<Hearthstone.UI.WidgetTemplate>(false))
            {
                var models = template.DataContext?.GetDataModels();
                if (models == null)
                {
                    continue;
                }
                foreach (var model in models)
                {
                    if (model != null && seen.Add(model))
                    {
                        values.Add(new KeyValuePair<string, object>(model.DataModelDisplayName, DialogData.Pairs(model, 0)));
                    }
                }
            }
            return PhraseTable.Words(values).Words;
        }

        // Options: DropdownControl.addItem gives each item the text of its value from the dropdown's text function
        internal static List<string> DropdownItems(DropdownControl dropdown, List<DropdownMenuItem> items)
        {
            var text = dropdown?.getItemTextCallback();
            if (text == null || items == null)
            {
                return null;
            }
            return items.ConvertAll(item => text(item.GetValue()));
        }

        internal static string RequestsHeader()
        {
            var invites = BnetFriendMgr.Get()?.GetReceivedInvites();
            return invites == null ? null : GameStrings.Format("GLOBAL_FRIENDLIST_REQUESTS_HEADER", invites.Count);
        }

        // Pack opening: the number of packs opened at once only exists as the argument the game passes to
        // MassPackOpeningHighlights.SetNumPacksOpened(n), recorded by the menu-packs-opened hook in Register
        internal static string PacksOpened() => s_packsOpened < 0 ? null : GameStrings.Format("GLUE_MASS_PACK_OPEN_PACKS_OPENED", s_packsOpened);

        private static int s_packsOpened = -1;

        // FatalErrorScreen: the first of FatalErrorMgr's messages, or the "reconnecting" text once it starts reconnecting
        internal static string ClosedSignText(string drawn)
        {
            var messages = FatalErrorMgr.Get()?.GetMessages();
            var first = messages != null && messages.Length > 0 ? messages[0].m_text : null;
            return OneOf(drawn, first, GameStrings.Get("GLOBAL_SPLASH_CLOSED_RECONNECTING"));
        }

        // WelcomeQuests.ShowQuests: the headline for a special quest, for quests shown at login, or for new quests only
        internal static string WelcomeQuestsHeadline(WelcomeQuests popup)
        {
            var request = popup?.Field<object>("m_showRequestData");
            if (request == null)
            {
                return null;
            }
            if ((bool)(MenuGameExtensions.Call(request, "IsSpecialQuestRequest") ?? false))
            {
                return GameStrings.Get("GLUE_SPECIAL_QUEST_NOTIFICATION_HEADER");
            }
            return GameStrings.Get(request.Field<bool>("m_fromLogin") ? "GLUE_QUEST_NOTIFICATION_HEADER" : "GLUE_QUEST_NOTIFICATION_HEADER_NEW_ONLY");
        }

        // AdventureWing: a locked wing's label is its definition's locked text (owned or to buy), "coming soon" or "requires"
        internal static string WingLocked(AdventureWing wing, string drawn)
        {
            var def = wing?.Field<AdventureWingDef>("m_WingDef");
            if (def == null)
            {
                return null;
            }
            var locked = GameStrings.Get(wing.Field<bool>("m_Owned") ? def.m_LockedLocString : def.m_LockedPurchaseLocString);
            return OneOf(drawn, locked, def.GetComingSoonLabel(), def.GetRequiresLabel());
        }

        // AbsDeckPickerTrayDisplay.SetHeaderText: the mode's name as the game last set it on this tray
        internal static string DeckPickerHeader(object tray)
        {
            if (!Hooks.IsInstalled("menu-deck-picker-header"))
            {
                return null;
            }
            return ReferenceEquals(tray, s_headerTray) ? s_header ?? "" : null;
        }
    }
}
