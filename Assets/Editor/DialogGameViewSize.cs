using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace XanaduYonder.EditorTools
{
    internal sealed class DialogGameViewSize : IDisposable
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private readonly EditorWindow window;
        private readonly object group;
        private readonly Type groupType;
        private readonly PropertyInfo selected;
        private readonly int oldIndex;
        private readonly List<int> added = new List<int>();

        public DialogGameViewSize()
        {
            var assembly = typeof(Editor).Assembly;
            var viewType = assembly.GetType("UnityEditor.GameView", true);
            window = EditorWindow.GetWindow(viewType, false, null, false);
            selected = viewType.GetProperty("selectedSizeIndex", Instance);
            oldIndex = (int)selected.GetValue(window, null);
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes", true);
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes = singleton.GetProperty("instance", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
            var enumType = assembly.GetType("UnityEditor.GameViewSizeGroupType", true);
            string target = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget).ToString();
            object enumValue = Enum.Parse(enumType, Enum.IsDefined(enumType, target) ? target : "Standalone");
            group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { enumValue });
            groupType = group.GetType();
        }

        public void Set(int width, int height)
        {
            var assembly = typeof(Editor).Assembly;
            var sizeType = assembly.GetType("UnityEditor.GameViewSize", true);
            var enumType = assembly.GetType("UnityEditor.GameViewSizeType", true);
            var value = Activator.CreateInstance(sizeType, Instance, null,
                new[] { Enum.Parse(enumType, "FixedResolution"), (object)width, height, "Dialog validation " + width + "x" + height }, null);
            int index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
            groupType.GetMethod("AddCustomSize").Invoke(group, new[] { value }); added.Add(index);
            selected.SetValue(window, index, null); window.Repaint();
        }

        public void Dispose()
        {
            selected.SetValue(window, oldIndex, null);
            for (int i = added.Count - 1; i >= 0; i--) groupType.GetMethod("RemoveCustomSize").Invoke(group, new object[] { added[i] });
            window.Repaint();
        }
    }
}
