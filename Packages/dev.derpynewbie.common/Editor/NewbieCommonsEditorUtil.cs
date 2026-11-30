using System;
using UnityEditor;
using UnityEngine;

namespace DerpyNewbie.Common.Editor
{
    public static class NewbieCommonsEditorUtil
    {
        public static void Log(object message, UnityEngine.Object context = null)
        {
            Debug.Log($"[NewbieCommons] {message}", context);
        }

        public static void LogError(object message, UnityEngine.Object context = null)
        {
            Debug.LogError($"[NewbieCommons] {message}", context);
        }

        [Obsolete("Obsolete from 0.7.0. Use NCGUI.HelpBoxWithButton instead")]
        public static void HelpBoxWithButton(
            string message, MessageType type,
            string button1Label = null, Action button1Action = null,
            string button2Label = null, Action button2Action = null,
            float buttonWidth = 100F)
        {
            NCGUI.HelpBoxWithButton(message, type, button1Label, button1Action, button2Label, button2Action,
                buttonWidth);
        }
    }
}