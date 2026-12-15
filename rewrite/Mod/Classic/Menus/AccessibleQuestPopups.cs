using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Assets;
using Hearthstone.DataModels;
using Hearthstone.InGameMessage;
using Hearthstone.InGameMessage.UI;
using Hearthstone.Progression;
using Hearthstone.UI;

// Build 54's accessibility blocks from QuestNotificationPopup (the daily/weekly quests popup at the main menu),
// QuestProgressToast, AchievementToast and MessagePopupDisplay (the game's own news messages), moved beside the game
// objects. Driven by the quest-* and message-* hooks (ClassicMenus.cs).
namespace Accessibility
{
    internal class AccessibleQuestNotificationPopup : AccessibleUI
    {
        private static readonly ConditionalWeakTable<QuestNotificationPopup, AccessibleQuestNotificationPopup> s_popups = new ConditionalWeakTable<QuestNotificationPopup, AccessibleQuestNotificationPopup>();

        // (ConditionalWeakTable.GetOrCreateValue isn't in the game's trimmed runtime)
        internal static AccessibleQuestNotificationPopup For(QuestNotificationPopup popup)
        {
            if (!s_popups.TryGetValue(popup, out var accessible))
            {
                accessible = new AccessibleQuestNotificationPopup();
                s_popups.Add(popup, accessible);
            }
            return accessible.Attach(popup);
        }

        private QuestNotificationPopup m_popup;
        private QuestListDataModel m_questListDataModel;
        private QuestPool.QuestPoolType m_questPoolType;
        private AccessibleListOfItems<AccessibleQuest> m_accessibleQuests;

        private const string CODE_HIDE = "CODE_HIDE";

        private AccessibleQuestNotificationPopup Attach(QuestNotificationPopup popup)
        {
            m_popup = popup;
            return this;
        }

        // QuestNotificationPopup.Initialize, before the game trims the list to one row (build 54 worked out the pool
        // type there)
        internal void OnInitialize(QuestListDataModel questListDataModel)
        {
            m_questListDataModel = questListDataModel;
            if (questListDataModel != null)
            {
                // Accessiblity getting the pool type
                for (int i = 0; i < questListDataModel.Quests.Count; i++)
                {
                    var quest = questListDataModel.Quests[i];

                    if (i > 0 && m_questPoolType != quest.PoolType)
                    {
                        m_questPoolType = QuestPool.QuestPoolType.NONE;
                        break;
                    }
                    m_questPoolType = quest.PoolType;
                }
            }
        }

        // QuestNotificationPopup.Hide and OnDestroy
        internal void OnHidden()
        {
            AccessibilityMgr.HideUI(this);
        }

        public void HandleAccessibleInput()
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_popup.Field<WidgetTemplate>("m_widget")?.TriggerEvent(CODE_HIDE);
            }
            else
            {
                m_accessibleQuests?.HandleAccessibleInput();
            }
        }

        public string GetAccessibleHelp()
        {
            var helpText = LocalizationUtils.Get(LocalizationKey.UI_QUEST_NOTIFICATION_POPUP_HELP);
            var continueHelp = AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;

            return AccessibleSpeechUtils.CombineSentences(helpText, continueHelp);
        }

        // QuestNotificationPopup.Show
        internal void ReadPopup()
        {
            if (m_questListDataModel == null)
            {
                return;
            }
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);

            var accessibleQuests = new List<AccessibleQuest>();
            foreach (var quest in m_questListDataModel.Quests)
            {
                accessibleQuests.Add(new AccessibleQuest(this, quest));
            }

            m_accessibleQuests = new AccessibleListOfItems<AccessibleQuest>(this, accessibleQuests);

            if (m_questPoolType == QuestPool.QuestPoolType.WEEKLY)
            {
                AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_PROGRESSION_WEEKLY_QUESTS_POPUP_TITLE"));
            }
            else
            {
                AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_PROGRESSION_DAILY_QUESTS_POPUP_TITLE"));
            }

            m_accessibleQuests.StartReading();
        }
    }

    internal static class AccessibleToasts
    {
        private sealed class Box { public QuestDataModel Value; }

        private static readonly ConditionalWeakTable<Hearthstone.Progression.QuestProgressToast, Box> s_questModels = new ConditionalWeakTable<Hearthstone.Progression.QuestProgressToast, Box>();

        // QuestProgressToast.Initialize kept the model (build 54's m_questDataModel)
        internal static void OnQuestToastInitialized(Hearthstone.Progression.QuestProgressToast toast, QuestDataModel model)
        {
            s_questModels.Remove(toast);
            s_questModels.Add(toast, new Box { Value = model });
        }

        // QuestProgressToast.Show (only when it has its toast, as in build 54)
        internal static void ReadQuestToast(Hearthstone.Progression.QuestProgressToast toast)
        {
            if (toast.Field<UnityEngine.Object>("m_toast") == null || !s_questModels.TryGetValue(toast, out var box) || box.Value == null)
            {
                return;
            }
            var questDataModel = box.Value;
            var quota = questDataModel.Quota;
            var progress = questDataModel.Progress;
            if (quota > 0)
            {
                AccessibilityMgr.OutputNotification(LocalizationUtils.Get(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_TITLE));
                AccessibilityMgr.OutputNotification(questDataModel.Description);
                AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, progress, quota));
            }
        }

        // AchievementToast.Show
        internal static void ReadAchievementToast(Hearthstone.Progression.AchievementToast toast)
        {
            AccessibilityMgr.Output(null, toast.Field<UberText>("m_text")?.Text);
        }
    }

    // MessagePopupDisplay's block: the game's news messages, read one after another, Enter for the next
    internal class AccessibleMessagePopup : AccessibleUI
    {
        private static readonly AccessibleMessagePopup s_instance = new AccessibleMessagePopup();

        internal static AccessibleMessagePopup Get() => s_instance;

        private Queue<MessageUIData> s_messagesToRead;
        private MessageModal m_messageModal;

        private static MethodInfo s_createDataModel;

        // MessageModal.SetMessageList, just before the game shows the messages (build 54's ReadMessages)
        internal void ReadMessages(MessageModal modal, List<MessageUIData> messages)
        {
            m_messageModal = modal;
            s_messagesToRead = new Queue<MessageUIData>(messages);
            AccessibilityMgr.ShowUI(this);
            ReadNextMessage();
        }

        // MessagePopupDisplay.OnMessageClosed
        internal void OnClosed()
        {
            AccessibilityMgr.HideUI(this);
        }

        private void ReadNextMessage()
        {
            if (s_messagesToRead == null || s_messagesToRead.Count == 0)
            {
                m_messageModal?.OnClosePressed();
            }
            else
            {
                var nextMessage = s_messagesToRead.Dequeue();
                ReadMessage(nextMessage);
            }
        }

        private static List<IDataModel> CreateDataModel(MessageUIData data)
        {
            // MessageDataModelFactory is internal to the game
            if (s_createDataModel == null)
            {
                s_createDataModel = typeof(MessageModal).Assembly.GetType("Hearthstone.InGameMessage.UI.MessageDataModelFactory")?.GetMethod("CreateDataModel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }
            return s_createDataModel?.Invoke(null, new object[] { data }) as List<IDataModel>;
        }

        private void ReadMessage(MessageUIData data)
        {
            List<IDataModel> list = CreateDataModel(data);
            if (list == null)
            {
                ReadNextMessage();
                return;
            }

            foreach (var item in list)
            {
                switch (item)
                {
                    case TextMessageContent i:
                        AccessibilityMgr.ShowUI(this);
                        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                        AccessibilityMgr.Output(this, i.TextBody);
                        break;
                    case ShopMessageContent i:
                        AccessibilityMgr.ShowUI(this);
                        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                        AccessibilityMgr.Output(this, i.TextBody);
                        break;
                    case TestDebugMessageUIData i:
                        AccessibilityMgr.ShowUI(this);
                        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                        AccessibilityMgr.Output(this, i.TestString);
                        break;
                    default:
                        ReadNextMessage();
                        return;
                }
            }
        }

        public void HandleAccessibleInput()
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
                ReadNextMessage();
            }
        }

        public string GetAccessibleHelp()
        {
            return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
        }
    }
}
