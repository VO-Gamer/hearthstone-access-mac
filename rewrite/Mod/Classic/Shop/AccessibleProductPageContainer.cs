using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from ProductPageContainer, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    // Build 54's ProductPageContainer block: the popup that has the focus while a product page is open; it speaks for
    // the page and hands it the keys
    internal class AccessibleProductPageContainer : AccessibleUI
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProductPageContainer, AccessibleProductPageContainer> s_containers = new System.Runtime.CompilerServices.ConditionalWeakTable<ProductPageContainer, AccessibleProductPageContainer>();

        internal static AccessibleProductPageContainer For(ProductPageContainer container)
        {
            if (container == null)
            {
                return null;
            }
            if (!s_containers.TryGetValue(container, out var accessible))
            {
                accessible = new AccessibleProductPageContainer { m_target = container };
                s_containers.Add(container, accessible);
            }
            return accessible;
        }

        private ProductPageContainer m_target;

        private AccessibleProductPage m_currentProductPage => AccessibleProductPage.For(m_target.Field<ProductPage>("m_currentProductPage"));

        // What build 54's product page code asked of m_container
        internal ProductDataModel Product => m_target.Product;

        internal ProductDataModel Variant => m_target.Variant;

        internal void Close() => m_target.Close();

        // Build 54's Close(regenerateMenu): the clean game's Close has no argument, so the hook reads it from here
        internal static bool s_regenerateOnClose;

        internal void Close(bool regenerateMenu)
        {
            s_regenerateOnClose = regenerateMenu;
            m_target.Close();
        }

        internal void OnOpenProductPage()
        {
            if (!AccessibilityUtils.CanSeeShop())
            {
                return;
            }

            AccessibilityMgr.ShowUI(this);
        }

        internal void HideThis(bool regenerateMenu = false)
        {
            if (!AccessibilityUtils.CanSeeShop())
            {
                return;
            }

            AccessibilityMgr.HideUI(this);
            AccessibleShop.Get().OnProductPageClosed(regenerateMenu);
        }

        internal void ReadProductPage()
        {
            m_currentProductPage?.ReadProductPage();
        }

        public void HandleAccessibleInput()
        {
            m_currentProductPage?.HandleAccessibleInput();
        }

        public string GetAccessibleHelp()
        {
            return m_currentProductPage?.GetAccessibleHelp();
        }
    }
}
