using System;

namespace Accessibility
{
    public class AccessibleAttackSpellController
    {
        private PowerTaskList m_taskList;

        public AccessibleAttackSpellController(PowerTaskList taskList)
        {
            m_taskList = taskList;
        }

        public void OnLaunchAttack()
        {
            try
            {
                AccessiblePlayDescriber.Get().OnAttack(m_taskList);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

		internal void OnBattlegroundsFinisherFinished()
		{
            try
            {
                AccessiblePlayDescriber.Get().BattlegroundsOnAttack(m_taskList);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
		}
	}
}
