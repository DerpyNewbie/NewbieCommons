using System;
using System.Collections.Generic;
using System.Reflection;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DerpyNewbie.Common.Editor
{
    /// <summary>
    /// Draws another object's inspector embedded inside the current inspector, behind a foldout.
    /// </summary>
    /// <remarks>
    /// Keep one instance per embedded slot (e.g. as a field of your Editor), and call <see cref="Dispose"/> in OnDisable
    /// so the cached editor gets destroyed.
    /// </remarks>
    public class EmbeddedInspector : IDisposable
    {
        // Objects whose inspector is currently being drawn embedded. Prevents infinite recursion on circular references.
        private static readonly HashSet<Object> DrawingTargets = new HashSet<Object>();

        private static readonly MethodInfo GetInspectorEditorTypeMethod = typeof(UdonSharpGUI).Assembly
            .GetType("UdonSharpEditor.UdonSharpCustomEditorManager")
            ?.GetMethod("GetInspectorEditorType", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private UnityEditor.Editor _editor;
        private SerializedObject _serializedObject;
        private float _bodyHeight = -1;
        private bool _expanded;

        public bool Expanded
        {
            get => _expanded;
            set
            {
                if (_expanded == value) return;
                _expanded = value;
                _bodyHeight = -1;
            }
        }

        /// <summary>
        /// When false, UdonSharpBehaviour targets are drawn without the UdonSharp header.
        /// </summary>
        /// <remarks>
        /// Custom editors draw the header themselves, so they must call
        /// <see cref="NCGUI.DrawDefaultUdonSharpBehaviourHeader(Object, bool, bool)"/> instead of UdonSharpGUI's for this to apply.
        /// </remarks>
        public bool DrawUdonSharpHeader { get; set; }

        /// <summary>
        /// Cached editor of the last drawn target. May be null if nothing has been expanded yet.
        /// </summary>
        public UnityEditor.Editor Editor => _editor;

        public EmbeddedInspector(bool expanded = false, bool drawUdonSharpHeader = true)
        {
            Expanded = expanded;
            DrawUdonSharpHeader = drawUdonSharpHeader;
        }

        /// <summary>
        /// Draws a foldout and, when expanded, the inspector of <paramref name="target"/>.
        /// </summary>
        public void Draw(Object target, GUIContent label = null)
        {
            if (target == null) return;

            Expanded = EditorGUILayout.Foldout(Expanded, label ?? new GUIContent(target.name), true);
            if (Expanded) DrawBody(target);
        }

        /// <summary>
        /// Draws an object reference field with a foldout and, when expanded, the inspector of the referenced object.
        /// </summary>
        public void DrawField(SerializedProperty property, GUIContent label = null)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                EditorGUILayout.PropertyField(property, label);
                return;
            }

            var rect = EditorGUILayout.GetControlRect();
            DrawFieldLine(rect, property, label);

            if (CanExpand(property) && Expanded) DrawBody(property.objectReferenceValue);
        }

        /// <summary>
        /// Height required by <see cref="DrawField(Rect, SerializedProperty, GUIContent)"/>.
        /// </summary>
        public float GetFieldHeight(SerializedProperty property, GUIContent label = null)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
                return EditorGUI.GetPropertyHeight(property, label, true);

            var height = EditorGUIUtility.singleLineHeight;
            if (!CanExpand(property) || !Expanded)
                return height;

            // ReorderableList queries element heights many times per repaint, so reuse the height measured while drawing.
            // SerializedObject is kept up to date by DrawField, no need to Update here.
            var serializedObject = GetSerializedObject(property.objectReferenceValue);
            if (_bodyHeight < 0)
            {
                _bodyHeight = 0;
                foreach (var child in GetVisibleProperties(serializedObject))
                    _bodyHeight += EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(child, true);
            }

            return height + _bodyHeight;
        }

        /// <summary>
        /// Rect version of <see cref="DrawField(SerializedProperty, GUIContent)"/>, usable in PropertyDrawers and ReorderableLists.
        /// </summary>
        /// <remarks>
        /// Draws the referenced object's serialized fields directly; custom editors and the UdonSharp header are not drawn.
        /// Use <see cref="GetFieldHeight"/> for the rect height.
        /// </remarks>
        /// <returns>true if the referenced object was modified.</returns>
        public bool DrawField(Rect rect, SerializedProperty property, GUIContent label = null)
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference)
            {
                EditorGUI.PropertyField(rect, property, label, true);
                return false;
            }

            var lineRect = new Rect(rect) { height = EditorGUIUtility.singleLineHeight };
            DrawFieldLine(lineRect, property, label);

            if (!CanExpand(property) || !Expanded)
                return false;

            var serializedObject = GetSerializedObject(property.objectReferenceValue);
            serializedObject.Update();

            var bodyHeight = 0F;
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var child in GetVisibleProperties(serializedObject))
                {
                    lineRect.y += lineRect.height + EditorGUIUtility.standardVerticalSpacing;
                    lineRect.height = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(lineRect, child, true);
                    bodyHeight += EditorGUIUtility.standardVerticalSpacing + lineRect.height;
                }
            }

            // Heights may change once modifications are applied (e.g. array resize), so re-measure on next query.
            _bodyHeight = GUI.changed ? -1 : bodyHeight;

            return serializedObject.ApplyModifiedProperties();
        }

        private void DrawFieldLine(Rect rect, SerializedProperty property, GUIContent label)
        {
            if (CanExpand(property))
            {
                var foldoutRect = new Rect(rect) { width = EditorGUIUtility.labelWidth };
                Expanded = EditorGUI.Foldout(foldoutRect, Expanded, GUIContent.none, false);
            }

            EditorGUI.PropertyField(rect, property, label);
        }

        private static bool CanExpand(SerializedProperty property)
        {
            return property.objectReferenceValue != null && !property.hasMultipleDifferentValues;
        }

        private SerializedObject GetSerializedObject(Object target)
        {
            if (_serializedObject != null && _serializedObject.targetObject == target)
                return _serializedObject;

            _serializedObject?.Dispose();
            _serializedObject = new SerializedObject(target);
            _bodyHeight = -1;
            return _serializedObject;
        }

        private static IEnumerable<SerializedProperty> GetVisibleProperties(SerializedObject serializedObject)
        {
            var iterator = serializedObject.GetIterator();
            if (!iterator.NextVisible(true))
                yield break;

            do
            {
                if (iterator.propertyPath == "m_Script")
                    continue;

                yield return iterator.Copy();
            } while (iterator.NextVisible(false));
        }

        private void DrawBody(Object target)
        {
            if (!DrawingTargets.Add(target))
            {
                EditorGUILayout.HelpBox($"'{target.name}' is already being drawn (circular reference).", MessageType.Warning);
                return;
            }

            try
            {
                using (new EditorGUI.IndentLevelScope())
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (target is UdonSharpBehaviour)
                        DrawUdonSharpBody(target);
                    else
                    {
                        UnityEditor.Editor.CreateCachedEditor(target, null, ref _editor);
                        _editor.OnInspectorGUI();
                    }
                }
            }
            finally
            {
                DrawingTargets.Remove(target);
            }
        }

        private void DrawUdonSharpBody(Object target)
        {
            // UdonSharp's editor for behaviours only draws through UI Toolkit, so the user's custom editor is created
            // directly here. Calling OnInspectorGUI on it would only draw Unity's default inspector.
            var editorType = GetUdonSharpCustomEditorType(target.GetType());
            if (editorType == null)
            {
                if (DrawUdonSharpHeader && UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;
                UdonSharpGUI.DrawVariables(target);
                return;
            }

            UnityEditor.Editor.CreateCachedEditor(target, editorType, ref _editor);

            using (new NCGUI.NoUdonSharpHeaderScope(!DrawUdonSharpHeader))
                _editor.OnInspectorGUI();
        }

        /// <returns>The custom editor type registered for the UdonSharpBehaviour type, or null if there is none.</returns>
        private static Type GetUdonSharpCustomEditorType(Type behaviourType)
        {
            // UdonSharpCustomEditorManager is internal, and resolves custom editors the same way UdonSharp's inspector does
            var editorType = GetInspectorEditorTypeMethod?.Invoke(null, new object[] { behaviourType }) as Type;
            return editorType != null && editorType.Name != "UdonSharpBehaviourOverrideEditor" ? editorType : null;
        }

        public void Dispose()
        {
            if (_editor != null) Object.DestroyImmediate(_editor);
            _editor = null;
            _serializedObject?.Dispose();
            _serializedObject = null;
        }
    }
}
