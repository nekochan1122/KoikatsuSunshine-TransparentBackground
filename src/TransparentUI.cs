using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KKS_TransparentBackground
{
    internal static class TransparentUI
    {
        private static readonly string[] GameCanvasNames =
        {
            "Canvas",
            "CustomRoot",
            "InfomationH",
            "FrontUIGroup",
            "StudioScene",
            "StudioCanvas"
        };

        private static readonly string[] PluginCanvasNames =
        {
            "KKPECanvas(Clone)",
            "BepInEx_Manager/MaterialEditorCanvas",
            "QuickAccessBoxCanvas(Clone)",
            "MaterialEditorCanvas",
            "BepInEx_Manager"
        };

        private static readonly List<CanvasGroup> CanvasGroups = new List<CanvasGroup>();
        private static bool enable;
        private static float alpha = 0.8f;

        public static float Alpha
        {
            get { return alpha; }
            set
            {
                alpha = Mathf.Clamp01(value);
                ApplyAlpha();
            }
        }

        public static bool Enable
        {
            get { return enable; }
            set
            {
                enable = value;
                ApplyAlpha();
            }
        }

        public static void BuildCanvasGroups()
        {
            CanvasGroups.Clear();

            IEnumerable<GameObject> canvases = Object.FindObjectsOfType<Canvas>()
                .Select(canvas => canvas.gameObject)
                .Where(obj => obj != null && GameCanvasNames.Any(name => obj.name.Contains(name)) && obj.name != "Canvas Pattern");

            foreach (GameObject canvasObject in canvases)
                AddCanvasGroup(canvasObject);

            GameObject customRoot = GameObject.Find("CustomRoot");
            if (customRoot != null)
                AddCanvasGroup(customRoot);

            foreach (string objectName in PluginCanvasNames)
            {
                GameObject obj = GameObject.Find(objectName);
                if (obj == null)
                    continue;
                Canvas canvas = obj.GetComponent<Canvas>() ?? obj.GetComponentInChildren<Canvas>(true);
                if (canvas != null)
                    AddCanvasGroup(canvas.gameObject);
            }

            ApplyAlpha();
        }

        private static void AddCanvasGroup(GameObject obj)
        {
            CanvasGroup group = obj.GetComponentInChildren<CanvasGroup>(true) ?? obj.AddComponent<CanvasGroup>();
            if (!CanvasGroups.Contains(group))
                CanvasGroups.Add(group);
        }

        private static void ApplyAlpha()
        {
            CanvasGroups.RemoveAll(group => group == null);
            if (CanvasGroups.Count == 0)
                return;

            foreach (CanvasGroup group in CanvasGroups)
                if (group != null)
                    group.alpha = enable ? alpha : 1f;
        }
    }
}

