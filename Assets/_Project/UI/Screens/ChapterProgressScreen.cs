using System;
using LastDescent.Flow;
using TMPro;
using UnityEngine;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// Local (per machine) chapter 1 progress, stored in PlayerPrefs under <see cref="Key"/> as the highest cleared
    /// node index (-1 = none). THE DESCENT (index 0) and MAYA TEMPLE (index 1) are playable for now; clearing a node
    /// counts every node before it as cleared too.
    /// </summary>
    public static class ChapterProgress
    {
        /// <summary>PlayerPrefs key holding the highest cleared chapter 1 node index.</summary>
        public const string Key = "LD.Chapter1.Cleared";

        /// <summary>Chapter 1 route nodes, in order.</summary>
        public static readonly string[] Nodes = { "THE DESCENT", "MAYA TEMPLE", "FROST RUINS", "ASHEN KEEP", "THE DEEP GATE" };

        /// <summary>Number of cleared chapter 1 nodes (0 … <see cref="Nodes"/>.Length); node i is cleared when i &lt; ClearedCount.</summary>
        public static int ClearedCount => Mathf.Clamp(PlayerPrefs.GetInt(Key, -1) + 1, 0, Nodes.Length);

        /// <summary>Record node <paramref name="index"/> as cleared. Never lowers the saved progress.</summary>
        public static void MarkCleared(int index)
        {
            if (index + 1 <= ClearedCount) return;
            PlayerPrefs.SetInt(Key, index);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Kit Phase 06 "31 CHAPTER 1 / THE ROAD BELOW / EDITABLE": the chapter map after Victory. The route art shows
    /// THE DESCENT cleared and the rest locked; from <see cref="ChapterProgress.ClearedCount"/>, cleared nodes are marked
    /// CLEARED and the next one UP NEXT (playable) or COMING SOON. NEXT MAP starts the next playable map (host, online).
    /// </summary>
    public static class ChapterProgressScreen
    {
        // Kit node labels: x, y, width, colour (Press Start 2P 11).
        private static readonly (float x, float y, float w, string color)[] NodeLabels =
        {
            (77, 479, 121, "#9b77ff"), (322, 479, 121, "#f6ff7f"), (572, 479, 121, "#82bcf9"),
            (825, 479, 110, "#fe9414"), (1072, 455, 143, "#ffffff"),
        };

        /// <summary>
        /// Build the screen under <paramref name="parent"/> (laid out in a kit frame). Returns the button to focus:
        /// NEXT MAP when <paramref name="nextMap"/> is given (it calls it), otherwise BACK TO MENU (calls <paramref name="back"/>).
        /// <paramref name="nextNote"/>, if any, is shown above NEXT MAP (e.g. why it is disabled).
        /// </summary>
        public static PixelButton Build(Transform parent, Action back, Action nextMap = null, string nextNote = null)
        {
            var f = Frame(parent);
            Art(f, "Map", LoadTexture("ChapterMap"), 0, 0, 1280, 720);
            Label(f, "Chapter", "CHAPTER 1", 52, 61, 288, 32, 32, Title);
            int cleared = ChapterProgress.ClearedCount;
            for (int i = 0; i < NodeLabels.Length; i++)
            {
                var n = NodeLabels[i];
                Label(f, ChapterProgress.Nodes[i], ChapterProgress.Nodes[i], n.x, n.y, n.w, 11, 11, Hex(n.color));
                // Not in the kit: the node's state under its name.
                string state = i < cleared ? "CLEARED"
                    : i == cleared ? (i < RunDirector.PlayableMaps ? "UP NEXT" : "COMING SOON") : null;
                if (state != null) Label(f, "State / " + ChapterProgress.Nodes[i], state, n.x, n.y + 18, n.w, 8, 8, Title, align: TextAlignmentOptions.Top);
            }
            var next = KitButton(f, "NEXT MAP", PixelButton.Variant.Primary, 1007, 619, 224, 54, nextMap);
            next.interactable = nextMap != null;
            Art(f, "Route", LoadTexture("ChapterRoute"), 7, 46, 1245, 702);
            // Not in the kit: why NEXT MAP is disabled (guest waits for the host, solo has no partner).
            if (!string.IsNullOrEmpty(nextNote))
                Label(f, "Next note", nextNote, 900, 595, 331, 10, 9, Title, align: TextAlignmentOptions.Right);
            var menu = KitButton(f, "BACK TO MENU", PixelButton.Variant.Secondary, 52, 620, 224, 54, back);
            return nextMap != null ? next : menu;
        }
    }
}
