using System;
using System.Collections;
using System.Collections.Generic;
using Accessibility;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using UnityEngine;

namespace HearthstoneAccess
{
    // Roadmap Phase 3, step 2: build 54's dialog readers that read drawn text, each rebuilt from the dialog's data (its
    // request's info, kept by PopupData, or the fields the game fills the texts from), running beside the old reader:
    // the old one still speaks and has the keys, and the two are compared in the log (Beside). The data readers say
    // exactly what build 54's do, in the same order: "Popup", the message, the menu's name and its first option with its
    // position. Labels on buttons come from the button's own string key (UIBButton.GetText), the game's data for a
    // label set in the dialog's layout.
    //
    // The other build 54 readers already take their words from data, so they need no second reader: BasicPopup and
    // the login popups (their info), SeasonEndDialog, CompletedQuestsUpdatedPopup, RankedIntroPopup,
    // RankedBonusStarsPopup and SetRotationRotatedBoostersPopup (their data models), DeckArchetypesIntroPopup (game
    // strings), CardListPopup (its info), LuckyDrawEventDialog (its data) and MercenariesZoneUnlockDialog (the bounty
    // set's record).
    internal static class DialogData
    {
        private static readonly Dictionary<string, Func<DialogBase, List<string>>> s_readers = new Dictionary<string, Func<DialogBase, List<string>>>
        {
            { "FriendlyChallengeDialog", FriendlyChallenge },
            { "BattlegroundsInviteDialog", BattlegroundsInvite },
            { "BattlegroundsSuggestDialog", BattlegroundsSuggest },
            { "OutstandingDraftTicketDialog", DraftTicket },
            { "PrivacyFeaturesPopup", Privacy },
            { "MercenariesSeasonRewardsDialog", MercenariesSeasonRewards },
        };

        // A dialog type's reader when it shows (dialog-shown-* hooks, the Mercenaries watch)
        internal static void Shown(DialogBase dialog, Action oldReader)
        {
            if (dialog == null || !s_readers.TryGetValue(dialog.GetType().Name, out var reader))
            {
                oldReader();
                return;
            }
            Beside.Run(dialog.GetType().Name, "shown", oldReader, () => reader(dialog), () => AccessibleDialog.HasFailed(dialog));
        }

        // ReconnectHelperDialog.ChangeState: the state's layout holds the buttons' labels
        internal static void ReconnectState(DialogBase dialog, Action oldReader)
        {
            Beside.Run("ReconnectHelperDialog", "state", oldReader, () => Reconnect(dialog), () => AccessibleDialog.HasFailed(dialog));
        }

        // What AccessibleMenu.StartReading says: the menu's name, then the first option with its position
        private static void Menu(List<string> words, string name, List<string> options)
        {
            if (name != null)
            {
                words.Add(name);
            }
            words.Add(options.Count == 0 ? LocalizedText.MENU_NO_ITEMS : AccessibleSpeech.MENU_OPTION(options[0], 1, options.Count));
        }

        private static string Label(DialogBase dialog, string field) => dialog.Field<UIBButton>(field)?.GetText();

        private static T InfoOf<T>(DialogBase dialog) where T : class => PopupData.For(dialog)?.Info as T;

        // FriendlyChallengeDialog.SetInfo: the message key from the challenge's kind, then the challenger's name
        private static List<string> FriendlyChallenge(DialogBase dialog)
        {
            var info = InfoOf<FriendlyChallengeDialog.Info>(dialog);
            if (info == null)
            {
                return null;
            }
            string key = "GLOBAL_FRIEND_CHALLENGE_BODY1";
            var challenges = FriendChallengeMgr.Get();
            if (challenges.IsChallengeTavernBrawl())
            {
                key = GameUtils.Is2v2Scenario(challenges.GetScenarioID()) ? "GLOBAL_FRIEND_CHALLENGE_TAVERN_BRAWL_BODY2" : "GLOBAL_FRIEND_CHALLENGE_TAVERN_BRAWL_BODY1";
            }
            else if (challenges.IsChallengeBacon() || info.m_partyType == Blizzard.GameService.SDK.Client.Integration.PartyType.BATTLEGROUNDS_PARTY)
            {
                key = "GLOBAL_FRIEND_CHALLENGE_BODY_BACON";
            }
            else if (CollectionManager.Get().ShouldAccountSeeStandardWild())
            {
                if (info.m_formatType == PegasusShared.FormatType.FT_STANDARD)
                {
                    key = "GLOBAL_FRIEND_CHALLENGE_BODY1_STANDARD";
                }
                else if (info.m_formatType == PegasusShared.FormatType.FT_WILD)
                {
                    key = "GLOBAL_FRIEND_CHALLENGE_BODY1_WILD";
                }
            }
            var words = new List<string> { LocalizedText.UI_POPUP, $"{GameStrings.Get(key)} {FriendUtils.GetUniqueName(info.m_challenger)}" };
            Menu(words, LocalizedText.GLOBAL_OPTIONS, new List<string> { Label(dialog, "m_acceptButton"), Label(dialog, "m_denyButton") });
            return words;
        }

        // BattlegroundsInviteDialog.SetInfo: a fixed message and the challenger's name
        private static List<string> BattlegroundsInvite(DialogBase dialog)
        {
            var info = InfoOf<FriendlyChallengeDialog.Info>(dialog);
            if (info == null)
            {
                return null;
            }
            var words = new List<string> { LocalizedText.UI_POPUP, $"{GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_BODY_BACON")} {FriendUtils.GetUniqueName(info.m_challenger)}" };
            Menu(words, LocalizedText.GLOBAL_OPTIONS, new List<string> { Label(dialog, "m_acceptButton"), Label(dialog, "m_denyButton") });
            return words;
        }

        // BattlegroundsSuggestDialog.SetInfo: who suggests (their name as the friends list shows it, when known), then
        // the player they suggest
        private static List<string> BattlegroundsSuggest(DialogBase dialog)
        {
            var info = InfoOf<BattlegroundsSuggestDialog.Info>(dialog);
            if (info == null)
            {
                return null;
            }
            string suggester = info.SuggesterName;
            var player = BnetPresenceMgr.Get().GetPlayer(info.SuggesterGameAccountId);
            if (player != null)
            {
                suggester = FriendUtils.GetUniqueNameWithColor(player);
            }
            var words = new List<string> { LocalizedText.UI_POPUP, $"{GameStrings.Format("GLOBAL_FRIEND_CHALLENGE_BODY_BATTLEGROUNDS_SUGGESTION", suggester)} {info.PlayerToInviteName}" };
            Menu(words, LocalizedText.GLOBAL_OPTIONS, new List<string> { Label(dialog, "m_acceptButton"), Label(dialog, "m_denyButton") });
            return words;
        }

        // OutstandingDraftTicketDialog.Show: the description counts the tickets; build 54's reader names its menu with it
        private static List<string> DraftTicket(DialogBase dialog)
        {
            var info = InfoOf<OutstandingDraftTicketDialog.Info>(dialog) ?? dialog.Field<OutstandingDraftTicketDialog.Info>("m_info");
            if (info == null)
            {
                return null;
            }
            var count = new[] { new GameStrings.PluralNumber { m_index = 0, m_number = info.m_outstandingTicketCount } };
            var ticket = (OutstandingDraftTicketDialog)dialog;
            var words = new List<string>();
            Menu(words, GameStrings.FormatPlurals("GLUE_OUTSTANDING_DRAFT_TICKET_DIALOG_DESC", count), new List<string>
            {
                GameStrings.Get(ticket.m_enterButton.m_ButtonText.Text), GameStrings.Get(ticket.m_cancelButton.m_ButtonText.Text)
            });
            return words;
        }

        // PrivacyFeaturesPopup.SetCurrentSettings: the feature's settings hold its three texts (string keys)
        private static List<string> Privacy(DialogBase dialog)
        {
            var settings = dialog.Field<object>("m_currentFeatureUISettings");
            if (settings == null)
            {
                return null;
            }
            var one = dialog.Field<UIBButton>("m_choiceOneButton");
            var two = dialog.Field<UIBButton>("m_choiceTwoButton");
            var go = dialog.Field<UIBButton>("m_continueButton");
            var options = new List<string>();
            // Build 54's buttons, as it found them (the continue button with the second choice's label, as it had it)
            if (one != null && one.isActiveAndEnabled)
            {
                options.Add(one.GetText());
            }
            if (two != null && two.isActiveAndEnabled)
            {
                options.Add(two.GetText());
            }
            if (go != null && go.isActiveAndEnabled)
            {
                options.Add(two.GetText());
            }
            var words = new List<string>
            {
                LocalizedText.UI_POPUP,
                GameStrings.Get(settings.Field<string>("titleText")),
                GameStrings.Get(settings.Field<string>("searchText")),
                GameStrings.Get(settings.Field<string>("successText")),
            };
            Menu(words, LocalizedText.GLOBAL_OPTIONS, options);
            return words;
        }

        // ReconnectHelperDialog.LoadState: the state's layout has one button (continue) or two (the choices)
        private static List<string> Reconnect(DialogBase dialog)
        {
            if (!(AccessibleDialog.For(dialog) is AccessibleReconnectHelperDialog accessible))
            {
                return null;
            }
            if (accessible.InProgress)
            {
                return new List<string> { LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RECONNECTING) };
            }
            var layouts = dialog.Field<object>("m_stateLayouts") as IDictionary;
            var state = dialog.Field<object>("m_state");
            var layout = layouts != null && state != null && layouts.Contains(state) ? layouts[state] : null;
            if (layout == null)
            {
                return null;
            }
            var options = layout.Field<bool>("m_twoButtons")
                ? new List<string> { layout.Field<string>("m_choiceOneButtonText"), layout.Field<string>("m_choiceTwoButtonText") }
                : new List<string> { layout.Field<string>("m_continueButtonText") };
            var words = new List<string> { LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_TITLE), accessible.AccessibleMenuText };
            Menu(words, LocalizedText.GLOBAL_OPTIONS, options);
            return words;
        }

        // MercenariesSeasonRewardsDialog.ShowWhenReady: the footer names the next reward's rating, unless this is the top one
        private static List<string> MercenariesSeasonRewards(DialogBase dialog)
        {
            var info = dialog.Field<MercenariesSeasonRewardsDialog.Info>("m_info");
            var records = LettucePlayDisplay.SortedRewardRecords;
            if (info == null || records == null)
            {
                return null;
            }
            var words = new List<string>
            {
                LocalizedText.UI_POPUP,
                GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_TITLE"),
                GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_HEADER"),
            };
            int index = records.FindIndex(r => r.ID == info.m_rewardAssetId);
            int rating = index >= 0 ? records[index].MinPublicRatingUnlock : 0;
            if (rating > 0)
            {
                words.Add($"{GameStrings.Get("GLUE_LETTUCE_SEASON_REWARD_DECKSELECT_TITLE_TEXT_RATING")} {rating}");
            }
            if (index >= 0 && index + 1 < records.Count)
            {
                words.Add(GameStrings.Format("GLUE_LETTUCE_SEASON_RATING_REWARD_FOOTER", records[index + 1].MinPublicRatingUnlock));
            }
            words.Add(AccessibleDialog.For(dialog)?.GetAccessibleHelp());
            return words;
        }

        // Roadmap Phase 3, step 1: the general reader's words from data, for a dialog with no reader of its own or a
        // popup outside the dialog manager. A dialog's request info and data model, and the data models of the widgets
        // it's made of (each widget's own DataContext, so nothing behind it). Titles and texts only (PhraseTable).
        internal static PhraseTable.Found GeneralWords(GameBinding.DialogInfo info)
        {
            var values = new List<KeyValuePair<string, object>>();
            var request = info.IsDialog ? PopupData.For(info.Key as DialogBase) : null;
            if (request?.Info != null)
            {
                foreach (var field in request.Info.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                {
                    if (field.FieldType == typeof(string))
                    {
                        values.Add(new KeyValuePair<string, object>(field.Name, field.GetValue(request.Info)));
                    }
                }
            }
            var seen = new HashSet<IDataModel>();
            if (request?.Model != null && seen.Add(request.Model))
            {
                values.Add(new KeyValuePair<string, object>(request.Model.DataModelDisplayName, Pairs(request.Model, 0)));
            }
            var root = info.Root != null ? info.Root : (info.Key as Component)?.gameObject;
            if (root != null)
            {
                int widgets = 0;
                foreach (var template in root.GetComponentsInChildren<WidgetTemplate>(false))
                {
                    if (++widgets > 40)
                    {
                        break;
                    }
                    var models = template.DataContext?.GetDataModels();
                    if (models == null)
                    {
                        continue;
                    }
                    foreach (var model in models)
                    {
                        if (model != null && seen.Add(model))
                        {
                            values.Add(new KeyValuePair<string, object>(model.DataModelDisplayName, Pairs(model, 0)));
                        }
                    }
                }
            }
            return values.Count == 0 ? null : PhraseTable.Words(values);
        }

        // A data model as name and value pairs (nested models and lists of them too, a few levels down)
        internal static List<KeyValuePair<string, object>> Pairs(IDataModelProperties model, int depth)
        {
            var pairs = new List<KeyValuePair<string, object>>();
            if (model?.Properties == null)
            {
                return pairs;
            }
            foreach (var property in model.Properties)
            {
                if (model.GetPropertyValue(property.PropertyId, out var value))
                {
                    pairs.Add(new KeyValuePair<string, object>(property.PropertyDisplayName, Plain(value, depth)));
                }
            }
            return pairs;
        }

        private static object Plain(object value, int depth)
        {
            switch (value)
            {
                case null:
                case string _:
                    return value;
                case IDataModelProperties model:
                    return depth < 3 ? Pairs(model, depth + 1) : null;
                case IEnumerable items:
                    var list = new List<object>();
                    foreach (var item in items)
                    {
                        if (list.Count >= 30)
                        {
                            break;
                        }
                        list.Add(Plain(item, depth));
                    }
                    return list;
                default:
                    return value;
            }
        }
    }
}
