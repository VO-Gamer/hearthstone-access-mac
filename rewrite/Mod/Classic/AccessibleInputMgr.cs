using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Accessibility
{
    class AccessibleInputMgr : MonoBehaviour
    {
        private static bool[] m_setMouseButtonDown = new bool[3];

        private static Vector3 m_setMousePosition = Vector3.zero;

        private void LateUpdate()
        {
            AccessibleUnityInput.Get().SetMousePosition(m_setMousePosition);

            for (int button = 0; button < m_setMouseButtonDown.Length; button++)
            {
                AccessibleUnityInput.Get().SetMouseButtonDown(button, m_setMouseButtonDown[button]);
                m_setMouseButtonDown[button] = false; // TODO: Would have to add a lot more logic if we wanted to hold/drag/etc. but don't think that'll be needed
            }

            if (AccessibleKey.TOGGLE_ACCESSIBILITY.IsPressed())
            {
                ToggleAccessibility();
            }

            if (AccessibleKey.SILENTLY_ENABLE_ACCESSIBILITY.IsPressed())
            {
                SilentlyEnableAccessibility();
            }

            if (AccessibleKey.SILENTLY_DISABLE_ACCESSIBILITY.IsPressed())
            {
                SilentlyDisableAccessibility();
            }

            // Debug stuff
            if (HearthstoneAccessConstants.DEV_MODE && Input.GetKeyUp(KeyCode.F6))
            {
                Vector3 dbgMousePos = Input.mousePosition;
                AccessibilityUtils.LogDebug($"[DBG] Mouse position is {dbgMousePos}");
            }
        }

        private void ToggleAccessibility()
        {
            AccessibleUnityInput.Get().ToggleEnabled();
            AccessibilityMgr.ToggleEnabled();
        }

        private void SilentlyEnableAccessibility()
        {
            AccessibleUnityInput.Get().SetEnabled();
            AccessibilityMgr.SetEnabled();
        }

        private void SilentlyDisableAccessibility()
        {
            AccessibleUnityInput.Get().SetDisabled();
            AccessibilityMgr.SetDisabled();
        }

        private static void ClickLeftMouseButtonImpl()
        {
            AccessibilityUtils.LogDebug($"[DBG] Clicked left mouse at {m_setMousePosition}");
            m_setMouseButtonDown[0] = true;
        }

        public static void ClickLeftMouseButton()
        {
            if (TryDirectCardClick() || TryDirectElementClick(right: false))
            {
                return;
            }
            ClickLeftMouseButtonImpl();
        }

        // The UI element (button) the code last pointed the simulated mouse at, outside matches (cleared when the
        // mouse moves anywhere else)
        private static PegUIElement s_targetElement;

        // The button behind something on screen: the element itself, its Clickable's element, an actor's collider's
        // element, or the only element inside it. Null when there's no single clear one (then the click is simulated).
        internal static PegUIElement FindElement(Component component)
        {
            if (component == null)
            {
                return null;
            }
            var element = component as PegUIElement ?? component.GetComponent<PegUIElement>();
            if (element != null)
            {
                return element;
            }
            var clickable = component as Hearthstone.UI.Clickable ?? component.GetComponent<Hearthstone.UI.Clickable>();
            if (clickable != null)
            {
                return clickable.PegUIElement();
            }
            var actor = component as Actor ?? component.GetComponent<Actor>();
            var collider = actor != null ? actor.GetCollider() : null;
            if (collider != null && collider.GetComponent<PegUIElement>() != null)
            {
                return collider.GetComponent<PegUIElement>();
            }
            var inside = component.GetComponentsInChildren<PegUIElement>(false);
            if (inside.Length == 1)
            {
                return inside[0];
            }
            var clickables = component.GetComponentsInChildren<Hearthstone.UI.Clickable>(false);
            if (clickables.Length == 1)
            {
                return clickables[0].PegUIElement();
            }
            return null;
        }

        private static bool InMatch => HearthstoneAccess.ClassicHooks.Active && GameState.Get() != null;

        // A click on a button outside a match, sent to the button itself (press then release, as build 54's
        // AccessibleWidgetUtils.ClickButton did) instead of a simulated click at its screen position
        private static bool TryDirectElementClick(bool right)
        {
            var element = s_targetElement;
            if (element == null || InMatch || !element.gameObject.activeInHierarchy || !element.IsEnabled())
            {
                return false;
            }
            try
            {
                if (!MouseCanReach(element))
                {
                    HearthstoneAccess.ModLog.Debug($"not pressing {element.name} directly: a click can't reach it, so a click on its spot, as build 54");
                    return false;
                }
                HearthstoneAccess.ModLog.Debug($"direct {(right ? "right " : "")}click on {element.name}");
                if (right)
                {
                    element.TriggerRightClick();
                }
                else
                {
                    // The same events, in the same order, as the game's own quick click (PegUI.MouseInputUpdate):
                    // some things listen for TAP only (the decks in My Decks), others for RELEASE
                    element.TriggerPress();
                    element.TriggerTap();
                    element.TriggerRelease();
                    element.TriggerReleaseAll(true);
                }
                return true;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("direct button click failed, using the simulated mouse: " + e);
                return false;
            }
        }

        // Whether a sighted player's click could reach this element. PegUI.FindHitElement takes the element on the object
        // its ray hits (the collider's own object, or its rigidbody's) or the one a PegUIElementProxy stands for (a widget
        // button's mesh colliders). One with no way in is only a picture of a button, and pressing it directly does
        // nothing (8 December 2026: the Arena's Play is a PlayButton whose collider the game turns off; the widget's
        // Clickable around it takes the click). Then the click goes to its spot on the screen, as build 54 did for every
        // button, and lands on whatever a sighted player's click would.
        private static bool MouseCanReach(PegUIElement element)
        {
            foreach (var collider in element.GetComponents<Collider>())
            {
                if (collider.enabled)
                {
                    return true;
                }
            }
            if (element.GetComponent<Rigidbody>() != null)
            {
                foreach (var collider in element.GetComponentsInChildren<Collider>(false))
                {
                    if (collider.enabled)
                    {
                        return true;
                    }
                }
            }
            foreach (var proxy in UnityEngine.Object.FindObjectsByType<PegUIElementProxy>(UnityEngine.FindObjectsSortMode.InstanceID))
            {
                if (proxy.Owner == element)
                {
                    var collider = proxy.GetComponent<Collider>();
                    if (collider != null && collider.enabled)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // The card the code last pointed the simulated mouse at (cleared when the mouse moves anywhere else)
        private static Card s_targetCard;

        internal static void SetTargetCard(Card card)
        {
            s_targetCard = card;
        }

        private static readonly System.Reflection.MethodInfo s_handleClickOnCard = ClassicGame.FindMethod(typeof(InputManager), "HandleClickOnCard", 2);

        // Whether a click now would go straight to the game for this card (no mouse aiming)
        internal static bool CanClickDirectly(Card card)
        {
            var input = InputManager.Get();
            return s_handleClickOnCard != null && input != null && GameState.Get() != null && HearthstoneAccess.ClassicHooks.Active
                && card != null && card.GetEntity() != null && (input.GetHeldCard() == null || IsTargetOnBoard(card));
        }

        // Choosing the target of a spell or battlecry while its card is held (player, 1 December 2026: Cold Snap on the
        // opponent's Ysera did nothing six times, with no error: the simulated click at Ysera's position never reached
        // her). The game's own click handling takes a target directly (InputManager.HandleClickOnCardInBattlefield, in
        // target mode: the held card is played on it, or the game says why it's not a valid target). A card in a hand
        // stays a simulated click.
        private static bool IsTargetOnBoard(Card card)
        {
            try
            {
                return GameState.Get().IsInTargetMode() && !(card.GetZone() is ZoneHand) && card.GetZone() != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // A click on a card in a match, sent straight to the game's own click handling for that card
        // (InputManager.HandleClickOnCard: pick up from hand, mulligan, choices, targets, attacks, hero power...)
        // instead of a simulated click at a screen position, which could land on the wrong card or not register.
        // Dropping a held card stays a simulated click (the game decides where it lands from the mouse; the slot the
        // player chose is given to it by the match-drop-slot hook).
        private static bool TryDirectCardClick()
        {
            var card = s_targetCard;
            if (!CanClickDirectly(card))
            {
                return false;
            }
            try
            {
                HearthstoneAccess.ModLog.Debug($"direct click on {card.GetEntity().GetName()}");
                s_handleClickOnCard.Invoke(InputManager.Get(), new object[] { card.gameObject, true });
                return true;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("direct card click failed, using the simulated mouse: " + e);
                return false;
            }
        }

        public static void ClickLeftMouseButton(Component component)
        {
            MoveMouseTo(component);
            ClickLeftMouseButtonImpl();
        }

        private static void ClickRightMouseButtonImpl()
        {
            AccessibilityUtils.LogDebug($"[DBG] Clicked right mouse at {m_setMousePosition}");
            m_setMouseButtonDown[1] = true;
        }

        internal static void ClickRightMouseButton()
        {
            if (TryDirectElementClick(right: true))
            {
                return;
            }
            ClickRightMouseButtonImpl();
        }

        private static void ClickMiddleMouseButton()
        {
            m_setMouseButtonDown[2] = true;
        }

        private static void SetMousePosition(Vector3 pos)
        {
            if (pos != m_setMousePosition)
			{
				s_targetCard = null;
				s_targetElement = null;
				AccessibilityUtils.LogDebug($"SetMousePosition{pos}");
			}
			m_setMousePosition = pos;
        }

        // Where the simulated mouse is being moved to (the game gets it at the end of this frame)
        internal static Vector3 AimedPosition => m_setMousePosition;

        internal static void MoveMouseTo(Component component)
        {
            if (component == null)
            {
                return;
            }
            MoveMouseToTransform(component.transform);
            if (component is Card card)
            {
                s_targetCard = card;
            }
            else if (!InMatch)
            {
                s_targetElement = FindElement(component);
            }
        }

        internal static Vector3 GetMousePosition(Component component)
        {
            return GetMousePosition(component.transform);
        }

        internal static void MoveMouseToTransform(Transform transform)
        {
            if (transform == null)
            {
                return;
            }

            MoveMouseToWorldPosition(transform.position);
        }

        internal static Vector3 GetMousePosition(Transform transform)
        {
            return GetMousePosition(transform.position);
        }

        public static void ClickCenterOfScreen()
        {
            MoveMouseToCenterOfScreen();
            ClickLeftMouseButton();
        }

        // A plain simulated click in the middle of the screen, never sent to the last button the mod pointed at: how a
        // sighted player clicks away a popup (SilentPopupWatch)
        internal static void SimulatedClickCenterOfScreen()
        {
            s_targetCard = null;
            s_targetElement = null;
            MoveMouseToCenterOfScreen();
            ClickLeftMouseButtonImpl();
        }

        public static void RightClickCenterOfScreen()
        {
            MoveMouseToCenterOfScreen();
            ClickRightMouseButton();
        }

        internal static void MoveMouseToCenterOfScreen()
        {
            var center = new Vector3(Screen.width / 2, Screen.height / 2);
            SetMousePosition(center);
        }

        internal static void MoveMouseToWorldPosition(Vector3 pos)
        {
            Vector3 screenPos = Camera.main.WorldToScreenPoint(pos);
            screenPos.z = 0;
            SetMousePosition(screenPos);
        }

        internal static Vector3 GetMousePosition(Vector3 worldPos)
        {
            Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
            screenPos.z = 0;
            return screenPos;
        }

        internal static void HideMouse()
        {
            SetMousePosition(Vector3.zero);
        }

        internal static bool IsMouseHidden()
		{
            return m_setMousePosition == Vector3.zero;
		}

        internal static void Click(Component component)
        {
            if (component == null)
            {
                return;
            }
            MoveMouseTo(component);
            ClickLeftMouseButton();
        }

        internal static void Click(GameObject gameObject)
        {
            if (gameObject == null)
            {
                return;
            }
            Click(gameObject.transform);
        }

        internal static void Click(Transform transform)
        {
            if (transform == null)
            {
                return;
            }
            MoveMouseTo(transform);
            ClickLeftMouseButton();
        }

        internal static void Click(Vector3 worldPosition)
        {
            SetMousePosition(worldPosition);
            ClickLeftMouseButton();
        }

        private static bool m_holdingAnyKeyDown;

        internal static bool AnyKeyUp()
        {
            var ret = false;

            if (Input.anyKey)
            {
                m_holdingAnyKeyDown = true;
            }

            if (!Input.anyKey)
            {
                if (m_holdingAnyKeyDown)
                {
                    ret = true;
                }

                m_holdingAnyKeyDown = false;
            }

            return ret;
        }

        internal static int? TryGetPressedNumKey()
        {
            for (var i = 0; i <= 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + i) || Input.GetKeyDown(KeyCode.Keypad0 + i))
                {
                    if (i == 0)
                    {
                        return 10;
                    } else
                    {
                        return i;
                    }
                }
            }

            return null;
        }
    }
}
