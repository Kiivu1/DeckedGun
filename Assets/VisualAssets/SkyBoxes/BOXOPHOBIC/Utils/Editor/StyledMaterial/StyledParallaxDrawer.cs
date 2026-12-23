// Cristian Pop - https://boxophobic.com/

using UnityEngine;
using UnityEditor;
using System;
using Boxophobic.Constants;

namespace Boxophobic.StyledGUI
{
    public class StyledParallaxDrawer : MaterialPropertyDrawer
    {
        bool showAdvancedSettings = false;

        public StyledParallaxDrawer()
        {
        }
        public override void OnGUI(Rect position, MaterialProperty prop, String label, MaterialEditor materialEditor)
        {
            float y = position.y;
            float height = EditorGUIUtility.singleLineHeight;

            EditorGUI.BeginChangeCheck();
            EditorGUI.showMixedValue = prop.hasMixedValue;

            Rect buttonRect = new Rect(position.x - 14, y, EditorGUIUtility.labelWidth - 1, height);
            Rect labelRect = new Rect(position.x, y, EditorGUIUtility.labelWidth - 1, height);
            Rect fieldRect = new Rect(position.x + EditorGUIUtility.labelWidth + 2, y, position.width - EditorGUIUtility.labelWidth - 2, height);
            Rect arrowRect = new Rect(position.x - 14, position.y - 2, 18, 18);

            GUIContent content = new GUIContent(label, "Min Steps X Max Steps Y Side Steps Z");
            //EditorGUI.LabelField(labelRect, label);

            if (GUI.Button(buttonRect, "", GUIStyle.none))
            {
                showAdvancedSettings = !showAdvancedSettings;
            }

            EditorGUI.LabelField(labelRect, content);
            Vector4 parallax = prop.vectorValue;

            parallax.w = EditorGUI.Slider(fieldRect, parallax.w, 0, 1);

            y += height + EditorGUIUtility.standardVerticalSpacing;

            if (showAdvancedSettings)
            {
                GUI.color = new Color(1, 1, 1, 0.19f);
                GUI.Label(arrowRect, "<size=8>▼</size>", Constant.HeaderStyle);
                GUI.color = Color.white;

                Rect xRect = new Rect(position.x, y, position.width, height);
                parallax.x = Mathf.Round(EditorGUI.Slider(xRect, "      Min Steps", parallax.x, 0, 32));

                y += height + EditorGUIUtility.standardVerticalSpacing;

                Rect yRect = new Rect(position.x, y, position.width, height);
                parallax.y = Mathf.Round(EditorGUI.Slider(yRect, "      Max Steps", parallax.y, 0, 32));

                y += height + EditorGUIUtility.standardVerticalSpacing;

                Rect zRect = new Rect(position.x, y, position.width, height);
                parallax.z = Mathf.Round(EditorGUI.Slider(zRect, "      Side Steps", parallax.z, 0, 4));
            }
            else
            {
                GUI.color = new Color(1, 1, 1, 0.19f);
                GUI.Label(arrowRect, "<size=8>►</size>", Constant.HeaderStyle);
                GUI.color = Color.white;
            }

            EditorGUI.showMixedValue = false;

            if (EditorGUI.EndChangeCheck())
            {
                prop.vectorValue = parallax;
            }
        }

        public override float GetPropertyHeight(MaterialProperty prop, string label, MaterialEditor editor)
        {
            if (showAdvancedSettings)
            {
                return EditorGUIUtility.singleLineHeight * 4f + EditorGUIUtility.standardVerticalSpacing * 3f;
            }
            else
            {
                return EditorGUIUtility.singleLineHeight;
            }
        }
    }
}