using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;

// Build 54's accessibility blocks from ChestRewardDisplay (reward chests: quests, Tavern Brawl, league promotion),
// MassPackOpeningSummary (after opening many packs) and ChooseDeckReward (choose a free deck), each moved into its own
// class beside the game object. The code is build 54's. ClassicPopups.cs drives them.
namespace Accessibility
{
    internal class AccessibleChestRewardDisplay : AccessibleUI
    {
        private static readonly AccessibleChestRewardDisplay s_instance = new AccessibleChestRewardDisplay();

        internal static AccessibleChestRewardDisplay For(ChestRewardDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private ChestRewardDisplay m_target;

        // What build 54 read after each ShowRewardChest call
        internal void Read(params string[] texts)
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_CHEST_REWARD_DISPLAY_TITLE), true);
            foreach (var text in texts)
            {
                AccessibilityMgr.Output(this, text);
            }
            AccessibilityMgr.Output(this, GetAccessibleHelp());
        }

        internal string BannerText => m_target.m_bannerUberText.Text;
        internal string DescText => m_target.m_descText.GetComponent<UberText>().Text;

    public void HandleAccessibleInput()
    {
        if (AccessibleKey.CONFIRM.IsPressed())
        {
            m_target.m_rewardChest.TriggerRelease();
        }
    }

    public string GetAccessibleHelp()
    {
        return LocalizationUtils.Format(LocalizationKey.UI_CHEST_REWARD_DISPLAY_HELP, AccessibleKey.CONFIRM);
    }
    }

    internal class AccessibleMassPackOpeningSummary : AccessibleUI
    {
        private static readonly AccessibleMassPackOpeningSummary s_instance = new AccessibleMassPackOpeningSummary();

        internal static AccessibleMassPackOpeningSummary For(MassPackOpeningSummary target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private MassPackOpeningSummary m_target;
        private MassPackOpeningSummaryDataModel m_dataModel => m_target.GetDataModel();
        private const int LEGENDARY_FALLBACK_THRESHOLD = 12;
        private void PressDoneButton() => m_target.PressDoneButton();

        // Build 54's code from here

	private AccessibleListOfItems<AccessibleMultilineText> m_accessibleEntries;

	public void ReadSummary()
	{
		AccessibilityMgr.ShowUI(this);
		m_accessibleEntries = new AccessibleListOfItems<AccessibleMultilineText>(this, new List<AccessibleMultilineText>(4));

		if (m_dataModel.NumLegendariesOpened > 0 && m_dataModel.NumLegendariesOpened <= LEGENDARY_FALLBACK_THRESHOLD)
		{
			m_accessibleEntries.Items.Add(new AccessibleMultilineText(this, LocalizationUtils.Format(LocalizationKey.MASS_PACK_OPENING_SUMMARY_LEGENDARY_COUNT, m_dataModel.LegendariesOpened.Count), AccessibleSpeechUtils.HumanizeList(m_dataModel.LegendariesOpened.Select((card) => card.Name).ToList())));
		}
		else
		{
			AddEntryIfNeeded(m_dataModel.LegendariesOpenedFallback, LocalizationKey.MASS_PACK_OPENING_SUMMARY_LEGENDARY_COUNT);
		}

		AddEntryIfNeeded(m_dataModel.EpicsOpened, LocalizationKey.MASS_PACK_OPENING_SUMMARY_EPIC_COUNT);
		AddEntryIfNeeded(m_dataModel.RaresOpened, LocalizationKey.MASS_PACK_OPENING_SUMMARY_RARE_COUNT);
		AddEntryIfNeeded(m_dataModel.CommonsOpened, LocalizationKey.MASS_PACK_OPENING_SUMMARY_COMMON_COUNT);

		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_MASS_PACK_OPEN_SUMMARY"));
		m_accessibleEntries.StartReading();
	}

	private void AddEntryIfNeeded(DataModelList<ClassCardCountDataModel> cardCounts, LocalizationKey key)
	{
		if (cardCounts.Count == 0)
		{
			return;
		}

		var totalCount = cardCounts.Select((cc) => cc.CardCount).Sum();

		string header = LocalizationUtils.Format(key, totalCount);
		var body = cardCounts.Select((cc) => LocalizationUtils.Format(LocalizationKey.MASS_PACK_OPENING_SUMMARY_CLASS_COUNT, cc.CardCount, cc.ClassName)).ToList();
		m_accessibleEntries.Items.Add(new AccessibleMultilineText(this, header, AccessibleSpeechUtils.HumanizeList(body)));
	}

	public void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			PressDoneButton();
		}
		else
		{
			m_accessibleEntries?.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		return LocalizationUtils.Format(LocalizationKey.MASS_PACK_OPENING_SUMMARY_HELP, AccessibleKey.CONFIRM);
	}
    }

    internal class AccessibleChooseDeckReward : AccessibleUI
    {
        private static readonly AccessibleChooseDeckReward s_instance = new AccessibleChooseDeckReward();

        internal static AccessibleChooseDeckReward For(ChooseDeckReward target)
        {
            if (s_instance.m_target != target)
            {
                s_instance.m_target = target;
                s_instance.m_curState = State.LOADING;
            }
            return s_instance;
        }

        private ChooseDeckReward m_target;
        private object[] m_buttonDataModels => m_target.Field<object[]>("m_buttonDataModels");

        // Build 54 counted the class buttons still loading (set in Start, counted down in SetupDataModelForButton)
        internal int m_numButtonsLoading;

        // Build 54's code from here

	private enum State { LOADING, CHOOSING };

	private AccessibleMenu m_chooseDeckMenu;
	private State m_curState = State.LOADING;

	internal void ReadChooseDeckUI()
    {
		m_curState = State.LOADING;

		m_chooseDeckMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.UI_CHOOSE_FREE_DECK_TITLE), null);

		for (int i = 0; i < m_buttonDataModels.Length; i++)
        {
			var classIndex = i;
			m_chooseDeckMenu.AddOption(GameStrings.GetClassName(GameUtils.ORDERED_HERO_CLASSES[i]), () => ChooseDeck(classIndex));
        }

        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
		m_chooseDeckMenu.StartReading();
		m_curState = State.CHOOSING;
    }

    private void ChooseDeck(int index)
    {
		m_target.SetSelectedButtonIndex(index);
		m_target.ChoiceConfirmed();
    }

    public void HandleAccessibleInput()
    {
		if (m_curState == State.LOADING)
        {
			return;
        }
		m_chooseDeckMenu?.HandleAccessibleInput();
    }

    public string GetAccessibleHelp()
    {
		if (m_curState == State.CHOOSING)
        {
			return m_chooseDeckMenu?.GetHelp();
        }

		return "";
    }
    }
}
