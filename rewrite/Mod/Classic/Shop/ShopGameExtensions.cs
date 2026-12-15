using System.Collections.Generic;
using Hearthstone.UI;

// What build 54 added to (or made internal in) the shop's game classes, as extensions over the clean game
namespace Accessibility
{
    internal static class ShopGameExtensions
    {
        // ShopTab.GetBlockedReasonText (added by build 54): why a locked tab can't be opened
        internal static void GetBlockedReasonText(this ShopTab tab, out string title, out string body)
        {
            title = string.Empty;
            body = string.Empty;
            if (tab.CurrentData != null && tab.CurrentData.Locked && (tab.CurrentData.LockedReason != 0 || tab.CurrentData.LockedReason != IGamemodeAvailabilityService.Status.READY))
            {
                title = GameStrings.Get("GLUE_STORE_UNAVAILABLE_REASON_TITLE_LOCKED");
                var statusKey = (string)MenuGameExtensions.CallStatic(typeof(ShopTab), "GetLocStrFromGamemodeStatus", tab.CurrentData.LockedReason);
                var modeName = (string)MenuGameExtensions.CallStatic(typeof(ShopTab), "GetDisplayableStringForGamemodeName", tab.CurrentData.LockedMode);
                body = GameStrings.Format(statusKey, modeName);
            }
        }

        // ShopTabController.GetVcTabId (added by build 54): the Runestones tab
        internal static string GetVcTabId() => "runestones";

        // ShopSlot.ClickOpen (added by build 54): open the product, as a click does
        internal static void ClickOpen(this ShopSlot slot)
        {
            var clickable = slot.GetComponent<Clickable>();
            clickable?.PegUIElement()?.TriggerRelease();
        }

        // Clickable.GetPegUIElement (made internal by build 54)
        internal static PegUIElement PegUIElement(this Clickable clickable) => MenuGameExtensions.Call(clickable, "GetOrCreatePegUIElement") as PegUIElement;

        // StoreManager.SetCanTapOutConfirmationUI (made internal by build 54)
        internal static void SetCanTapOutConfirmationUI(this StoreManager manager, bool closeConfirmationUI) => MenuGameExtensions.Call(manager, "SetCanTapOutConfirmationUI", closeConfirmationUI);
    }
}
