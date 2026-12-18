using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Flow: keep one editable view of the original sheet. Point rows can be reordered in Excel,
    // so pair the two coordinates by their keys and never keep a second copy of the values.
    internal sealed class CameraPointTable
    {
        readonly Dictionary<string, int> rows = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly HashSet<int> indices = new HashSet<int>();
        readonly CameraZoomTuning layout = new CameraZoomTuning();
        internal bool Contains(int row) => indices.Contains(row);

        internal static CameraPointTable Bind(string[] source)
        {
            var table = new CameraPointTable();
            for (int i = 1; i < source.Length; i++)
            {
                string[] cells = source[i].Split(',');
                if (cells.Length != 5) continue;
                string Field(int n) => cells[n].Trim().Trim('"');
                if (Field(1) != "Camera" || Field(2) == "Default") continue;
                string key = Field(2) + "," + Field(3);
                if (!table.rows.TryAdd(key, i)) return null;
                table.indices.Add(i);
            }
            // Fall back to the regular row editor for an incomplete or malformed point set.
            foreach (string name in new[] { "Speed", "Acceleration" })
            {
                int count = name == "Speed" ? table.layout.Speed.Length : table.layout.Acceleration.Length;
                for (int i = 1; i <= count; i++)
                    if (!table.rows.ContainsKey($"{name}{i:00},Input") || !table.rows.ContainsKey($"{name}{i:00},Response"))
                        return null;
            }
            return table.rows.Count == 2 * (table.layout.Speed.Length + table.layout.Acceleration.Length) ? table : null;
        }

        internal void Draw(string[] lines)
        {
            DrawCurve(lines, "Speed", "速度（m/s）", layout.Speed.Length);
            DrawCurve(lines, "Acceleration", "加速度（m/s²）", layout.Acceleration.Length);
        }

        void DrawCurve(string[] lines, string name, string unit, int count)
        {
            const float width = 96;
            EditorGUILayout.Space(5);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("点位", EditorStyles.boldLabel, GUILayout.MinWidth(65));
                GUILayout.Label(unit, EditorStyles.boldLabel, GUILayout.Width(width));
                GUILayout.Label(name == "Speed" ? "响应  0 至 1" : "响应  −1 至 1", EditorStyles.boldLabel, GUILayout.Width(width));
            }
            for (int i = 1; i <= count; i++)
            {
                string id = $"{name}{i:00}";
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label((name == "Speed" ? "速度 " : "变速 ") + i.ToString("00"), GUILayout.ExpandWidth(true));
                    Field(rows[id + ",Input"]);
                    Field(rows[id + ",Response"]);
                }
            }
            void Field(int i)
            {
                string row = lines[i];
                int start = row.LastIndexOf(',') + 1;
                string value = row.Substring(start).Trim().Trim('"');
                string edited = EditorGUILayout.TextField(value, GUILayout.Width(width));
                if (value != edited) lines[i] = row.Substring(0, start) + edited;
            }
        }
    }
}
