using System;
using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DerpyNewbie.Common.Editor
{
    /// <summary>
    /// GUI helpers shared across NewbieCommons editors.
    /// </summary>
    public static class NCGUI
    {
        /// <summary>
        /// Whether <see cref="DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/> currently skips the header.
        /// </summary>
        /// <seealso cref="NoUdonSharpHeaderScope"/>
        public static bool IsUdonSharpHeaderSuppressed { get; private set; }

        private static readonly Stack<bool> UdonSharpHeaderSuppressionStack = new Stack<bool>();

        /// <summary>
        /// Begins a region where <see cref="DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/> skips the header.
        /// Must be paired with <see cref="EndNoUdonSharpHeader"/>.
        /// </summary>
        /// <param name="noHeader">false to force the header back on, e.g. in a nested region.</param>
        public static void BeginNoUdonSharpHeader(bool noHeader = true)
        {
            UdonSharpHeaderSuppressionStack.Push(IsUdonSharpHeaderSuppressed);
            IsUdonSharpHeaderSuppressed = noHeader;
        }

        /// <summary>
        /// Ends a region started with <see cref="BeginNoUdonSharpHeader"/>.
        /// </summary>
        public static void EndNoUdonSharpHeader()
        {
            if (UdonSharpHeaderSuppressionStack.Count == 0)
            {
                NewbieCommonsEditorUtil.LogError("EndNoUdonSharpHeader was called without matching BeginNoUdonSharpHeader");
                return;
            }

            IsUdonSharpHeaderSuppressed = UdonSharpHeaderSuppressionStack.Pop();
        }

        /// <summary>
        /// Skips the UdonSharp header drawn by <see cref="DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/>
        /// while the scope is alive, e.g. when drawing another editor's OnInspectorGUI inside your own.
        /// </summary>
        /// <example>
        /// <code>
        /// using (new NCGUI.NoUdonSharpHeaderScope())
        ///     editor.OnInspectorGUI();
        /// </code>
        /// </example>
        /// <remarks>
        /// Scope version of <see cref="BeginNoUdonSharpHeader"/> / <see cref="EndNoUdonSharpHeader"/>.
        /// </remarks>
        public class NoUdonSharpHeaderScope : GUI.Scope
        {
            /// <param name="noHeader">false to force the header back on, e.g. in a nested scope.</param>
            public NoUdonSharpHeaderScope(bool noHeader = true)
            {
                BeginNoUdonSharpHeader(noHeader);
            }

            protected override void CloseScope()
            {
                EndNoUdonSharpHeader();
            }
        }

        /// <summary>
        /// Drop-in replacement for <see cref="UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/>
        /// for custom editors.
        /// Skips the header inside <see cref="BeginNoUdonSharpHeader"/> / <see cref="EndNoUdonSharpHeader"/> or a
        /// <see cref="NoUdonSharpHeaderScope"/>, which <see cref="EmbeddedInspector"/> uses
        /// when <see cref="EmbeddedInspector.DrawUdonSharpHeader"/> is disabled.
        /// </summary>
        /// <returns>true if the inspector should stop drawing, same as UdonSharpGUI.</returns>
        public static bool DrawDefaultUdonSharpBehaviourHeader(Object target, bool skipLine = false, bool drawScript = true)
        {
            return !IsUdonSharpHeaderSuppressed &&
                   UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target, skipLine, drawScript);
        }

        /// <inheritdoc cref="DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/>
        public static bool DrawDefaultUdonSharpBehaviourHeader(Object[] targets, bool skipLine = false, bool drawScript = true)
        {
            return !IsUdonSharpHeaderSuppressed &&
                   UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(targets, skipLine, drawScript);
        }

        /// <summary>
        /// Draws a help box with up to two buttons on its right side.
        /// </summary>
        public static void HelpBoxWithButton(
            string message, MessageType type,
            string button1Label = null, Action button1Action = null,
            string button2Label = null, Action button2Action = null,
            float buttonWidth = 100F)
        {
            if (button1Label != null)
                EditorGUILayout.BeginHorizontal();
            EditorGUILayout.HelpBox(message, type, true);

            if (button2Label != null)
                EditorGUILayout.BeginVertical(GUILayout.Width(buttonWidth));

            if (button1Label != null &&
                GUILayout.Button(button1Label, GUILayout.Width(buttonWidth), GUILayout.ExpandHeight(button2Label == null)))
                button1Action?.Invoke();

            if (button2Label != null && GUILayout.Button(button2Label))
                button2Action?.Invoke();

            if (button2Label != null)
                EditorGUILayout.EndVertical();

            if (button1Label != null)
                EditorGUILayout.EndHorizontal();
        }
    }
}
