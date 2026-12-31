using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    public sealed class SeedBalanceDisplay : MonoBehaviour
    {
        Text amount;
        int displayed = -1;

        public static void Create(Transform shopPage)
        {
            if (shopPage == null) return;
            var root = SeedRewardPage.Box(shopPage, "SeedBalance",
                Vector2.zero, new Vector2(238f, 65f), new Color32(255, 239, 200, 255));
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.anchoredPosition = new Vector2(0f, 200f);
            var display = root.gameObject.AddComponent<SeedBalanceDisplay>();
            SeedRewardPage.Picture(root, "Seed", Resources.Load<Sprite>("Victory/Seed"),
                new Vector2(-78f, 0f), new Vector2(42f, 42f));
            var go = new GameObject("Balance", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(root, false);
            display.amount = go.GetComponent<Text>();
            display.amount.font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            if (display.amount.font == null) display.amount.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            display.amount.fontSize = 28;
            display.amount.color = new Color32(109, 77, 36, 255);
            display.amount.alignment = TextAnchor.MiddleCenter;
            display.amount.raycastTarget = false;
            display.amount.rectTransform.anchoredPosition = new Vector2(26f, 0f);
            display.amount.rectTransform.sizeDelta = new Vector2(160f, 57f);
            display.Update();
        }

        void Update()
        {
            int balance = Mathf.Max(0, PlayerProfile.Current.seeds);
            if (balance == displayed || amount == null) return;
            displayed = balance;
            amount.text = balance + " Seeds";
        }
    }
}
