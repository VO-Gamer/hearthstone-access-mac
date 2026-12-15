using System;
using System.Collections.Generic;

namespace Accessibility
{
	class AccessibleBattlegroundsLeaderboardMgr
	{
		private static AccessibleBattlegroundsLeaderboardMgr s_instance;

		private bool m_readingLeaderboard;

		private AccessibleListOfItems<AccessiblePlayerLeaderboardTeam> m_accessibleTeams;

		private AccessibleMenu m_boardMenu;

		internal static AccessibleBattlegroundsLeaderboardMgr Get()
		{
			if (s_instance == null)
			{
				s_instance = new AccessibleBattlegroundsLeaderboardMgr();
			}

			return s_instance;
		}

		public void ReadNextOpponent() => ReadPositionedTeam(GetPlayerTeam(nextOpponent: true), readAll: false);

		public void ReadMyself() => ReadPositionedTeam(GetPlayerTeam(nextOpponent: false), readAll: false);

		public void ReadNextOpponentToEnd() => ReadPositionedTeam(GetPlayerTeam(nextOpponent: true), readAll: true);

		public void ReadMyselfToEnd() => ReadPositionedTeam(GetPlayerTeam(nextOpponent: false), readAll: true);

		private static PlayerLeaderboardTeam GetPlayerTeam(bool nextOpponent)
		{
			var manager = PlayerLeaderboardManager.Get();
			var tile = nextOpponent ? manager.GetNextOpponentTile() : manager.GetMyTile();
			return tile == null ? null : tile.m_parent;
		}

		private void ReadPositionedTeam(PlayerLeaderboardTeam team, bool readAll)
		{
			var accessibleTeam = CreateAccessibleTeam(team);
			if (accessibleTeam?.GetCard() == null)
			{
				AccessibilityMgr.Output(AccessibleGameplay.Get(), LocalizedText.MENU_NO_ITEMS);
				return;
			}

			if (readAll)
			{
				accessibleTeam.ReadAllLines();
			}
			else
			{
				StartReadingLeaderboard(team);
			}
		}

		internal int GetNumTeamsAlive()
		{
			var manager = PlayerLeaderboardManager.Get();
			var teams = manager == null ? null : manager.Teams();
			int alive = 0;
			if (teams == null)
			{
				return alive;
			}

			foreach (var team in teams)
			{
				if (team == null)
				{
					continue;
				}
				foreach (var member in team.Members)
				{
					if (member != null && member.Entity?.GetRealTimeRemainingHP() > 0)
					{
						alive++;
						break;
					}
				}
			}
			return alive;
		}

		internal bool HandleAccessibleInput()
		{
			if (m_readingLeaderboard && m_boardMenu != null)
			{
				m_boardMenu.HandleAccessibleInput();
				return true;
			}
			if (m_readingLeaderboard && AccessibleKey.CONFIRM.IsPressed() && m_accessibleTeams != null)
			{
				AccessiblePlayerLeaderboardTeam itemBeingRead = m_accessibleTeams.GetItemBeingRead();
				var team = itemBeingRead?.Team;
				Action back = () =>
				{
					m_boardMenu = null;
					StartReadingLeaderboard(team);
				};
				if (itemBeingRead != null)
				{
					m_boardMenu = MacAddOns.First("LeaderboardMenu", a => a.LeaderboardMenu(AccessibleGameplay.Get(), itemBeingRead.GetHeroes(), back));
					if (m_boardMenu != null)
					{
						m_boardMenu.StartReading();
						return true;
					}
				}
			}
			if (AccessibleKey.BATTLEGROUNDS_READ_LEADERBOARD.IsPressed() && !m_readingLeaderboard)
			{
				StartReadingLeaderboard();
				return true;
			}
			else if (AccessibleKey.BACK.IsPressed() && m_readingLeaderboard)
			{
				StopReadingLeaderboard();
				AccessibleInputMgr.HideMouse();
				return true;
			}
			else if (m_readingLeaderboard)
			{
				AccessibleInputMgr.MoveMouseTo(m_accessibleTeams.GetItemBeingRead()?.GetCard());

				return m_accessibleTeams.HandleAccessibleInput();
			}

			return false;
		}

		internal void StartReadingLeaderboard(PlayerLeaderboardTeam preferredTeam = null)
		{
			var manager = PlayerLeaderboardManager.Get();
			var teams = manager == null ? null : manager.Teams();
			var accessibleTeams = new List<AccessiblePlayerLeaderboardTeam>();
			int fromIndex = 0;

			if (teams != null)
			{
				foreach (var team in teams)
				{
					var accessibleTeam = CreateAccessibleTeam(team);
					if (accessibleTeam?.GetCard() == null)
					{
						continue;
					}
					if (team == preferredTeam)
					{
						fromIndex = accessibleTeams.Count;
					}
					accessibleTeams.Add(accessibleTeam);
				}
			}

			if (accessibleTeams.Count == 0)
			{
				StopReadingLeaderboard();
				AccessibilityMgr.Output(AccessibleGameplay.Get(), LocalizedText.MENU_NO_ITEMS);
				return;
			}
			m_accessibleTeams = new AccessibleListOfItems<AccessiblePlayerLeaderboardTeam>(AccessibleGameplay.Get(), accessibleTeams);
			m_readingLeaderboard = true;
			m_accessibleTeams.StartReadingFromIndex(fromIndex);
		}

		internal void StopReadingLeaderboard()
		{
			m_readingLeaderboard = false;
			m_boardMenu = null;
		}

		internal bool IsReadingLeaderboard()
		{
			return m_readingLeaderboard;
		}

		private static AccessiblePlayerLeaderboardTeam CreateAccessibleTeam(PlayerLeaderboardTeam team)
		{
			if (team == null)
			{
				return null;
			}
			switch (team)
			{
				case PlayerLeaderboardTeam solo when solo.GetType().Name == "PlayerLeaderboardSoloTeam": // internal game class
					return new AccessiblePlayerLeaderboardSoloTeam(AccessibleGameplay.Get(), solo);
				case PlayerLeaderboardTeam duos when duos.GetType().Name == "PlayerLeaderboardDuosTeam": // internal game class
					return new AccessiblePlayerLeaderboardDuosTeam(AccessibleGameplay.Get(), duos);
			}
			return null;
		}
	}
}
