using System;
using UnityEngine;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>"How to play" screen, kit Phase 06 "Screen / guide": controls panel, objectives panel and BACK.</summary>
    public static class GuideScreen
    {
        private static readonly (string key, string action)[] Controls =
        {
            ("WASD", "Move"),
            ("LMB / SPACE", "Attack"), // not in the kit mockup; the game's main action
            ("E", "Interact / pick up"),
            ("SHIFT", "Use personal skill"),
            ("1–4", "Select equipment slot"),
            ("H", "Use healing potion"),
            ("LMB / RMB", "Place / cancel trap"),
            ("ESC", "Open the in-match menu"),
        };

        private static readonly (string title, string text)[] Objectives =
        {
            ("ROUND 1", "Clear the opening room together."),
            ("ATTACKER", "Push into the next rooms and defeat enemies."),
            ("DEFENDER", "Hold the corridor, select a trap and place it within range."),
            ("BOSS ROOM", "Take down the Guardian. Help a downed ally when a rescue is available."),
        };

        /// <summary>Build the screen (hidden) under <paramref name="parent"/>. Returns its root and the BACK button.</summary>
        public static RectTransform Build(Transform parent, Action back, out PixelButton backButton)
        {
            var root = Layer(parent, "Guide", ScreenBg);
            root.GetComponent<UnityEngine.UI.Image>().raycastTarget = true; // blocks clicks to the screen behind
            var f = Frame(root);
            Label(f, "Eyebrow", "LAST DESCENT / FIELD GUIDE", 54, 43, 1170, 20, 14, Title);
            Label(f, "Heading", "HOW TO PLAY", 54, 80, 1170, 40, 29, Paper);
            Label(f, "Lead", "Survive together. Clear the dungeon and take down the Guardian.", 54, 136, 1170, 25, 18, Muted, false);

            var controls = Panel(f, "Controls", 54, 188, 553, 400, Hex("#101621"), Hex("#3d4d66"));
            Box(controls, "Top rule", 2, 2, 549, 3, Title);
            Label(controls, "Title", "PC CONTROLS", 25, 26, 480, 24, 17, Hex("#5ed4de"));
            for (int i = 0; i < Controls.Length; i++)
            {
                float y = 77 + 40 * i;
                Label(controls, Controls[i].key, Controls[i].key, 24, y, 158, 18, 13, Title);
                Label(controls, Controls[i].action, Controls[i].action, 187, y - 3, 335, 24, 17, Paper, false);
            }

            var goals = Panel(f, "Objectives and roles", 631, 188, 595, 400, Hex("#101621"), Hex("#3d4d66"));
            Box(goals, "Top rule", 2, 2, 591, 3, Title);
            Label(goals, "Title", "TEAM OBJECTIVES", 25, 26, 545, 24, 17, Hex("#5ed4de"));
            for (int i = 0; i < Objectives.Length; i++)
            {
                float y = 75 + 72 * i;
                Label(goals, Objectives[i].title, Objectives[i].title, 24, y, 532, 18, 13, Title);
                Label(goals, Objectives[i].title + " text", Objectives[i].text, 24, y + 24, 535, 44, 16, Paper, false);
            }

            backButton = KitButton(f, "BACK", PixelButton.Variant.Secondary, 54, 627, 224, 54, back);
            root.gameObject.SetActive(false);
            return root;
        }
    }
}
