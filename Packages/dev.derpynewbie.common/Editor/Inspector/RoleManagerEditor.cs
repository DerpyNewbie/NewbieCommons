using System;
using System.Collections.Generic;
using System.Linq;
using DerpyNewbie.Common.Role;
using UdonSharpEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace DerpyNewbie.Common.Editor.Inspector
{
    [CustomEditor(typeof(RoleManager))]
    public class RoleManagerEditor : UnityEditor.Editor
    {
        private List<Issue> _issues = new List<Issue>();

        private ReorderableList _rolesList;
        private readonly List<EmbeddedInspector> _roleInspectors = new List<EmbeddedInspector>();
        private ReorderableList _playersList;
        private readonly List<EmbeddedInspector> _playerInspectors = new List<EmbeddedInspector>();
        private bool _refreshPending;
        private int _roleDragIndex = -1;

        private static float ElementPadding => EditorGUIUtility.standardVerticalSpacing;

        // Keeps the foldout arrow from overlapping the ReorderableList drag handle
        private const float FoldoutMargin = 12F;

        private void OnEnable()
        {
            FindIssues();
        }

        private void OnDisable()
        {
            if (_refreshPending && target != null)
                Refresh();

            _roleInspectors.ForEach(inspector => inspector.Dispose());
            _playerInspectors.ForEach(inspector => inspector.Dispose());
        }

        public override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            serializedObject.Update();

            var roles = serializedObject.FindProperty("availableRoles");
            var players = serializedObject.FindProperty("players");

            if (DrawIssues())
            {
                var defaultRoleData = roles.GetArrayElementAtIndex(0).objectReferenceValue as RoleData;
                EditorGUILayout.HelpBox(
                    $"Default role will be '{(defaultRoleData != null ? defaultRoleData.RoleName : null)}'\n{players.arraySize} players will be processed with assigned roles.",
                    MessageType.Info);
            }

            EditorGUILayout.Space();

            if (_rolesList == null || _playersList == null)
            {
                _rolesList = new ReorderableList(serializedObject, roles)
                {
                    drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Roles"),
                    elementHeightCallback = index =>
                        GetInspector(_roleInspectors, index).GetFieldHeight(roles.GetArrayElementAtIndex(index)) +
                        ElementPadding * 2,
                    drawElementCallback = (rect, index, _, _) =>
                    {
                        rect.y += ElementPadding;
                        rect.xMin += FoldoutMargin;
                        var element = roles.GetArrayElementAtIndex(index);
                        var role = element.objectReferenceValue as RoleData;
                        var label = GetRoleLabel(role, index);

                        var labelRect = new Rect(rect)
                            { width = EditorGUIUtility.labelWidth, height = EditorGUIUtility.singleLineHeight };
                        HandleRoleDrag(labelRect, role, index);

                        if (GetInspector(_roleInspectors, index).DrawField(rect, element, label))
                            _refreshPending = true;
                    },
                    onAddDropdownCallback = (rect, _) =>
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("Add and assign generated RoleData"), false, () =>
                        {
                            GenerateRole(roles);

                            // Auto-expand element
                            GetInspector(_roleInspectors, roles.arraySize - 1).Expanded = true;

                            FindIssues();
                        });

                        menu.AddItem(new GUIContent("Add empty element"), false, () =>
                        {
                            ++roles.arraySize;
                            roles.GetArrayElementAtIndex(roles.arraySize - 1).objectReferenceValue = null;
                            roles.serializedObject.ApplyModifiedProperties();

                            FindIssues();
                        });

                        menu.DropDown(rect);
                    },
                    onRemoveCallback = list =>
                    {
                        var obj = roles.GetArrayElementAtIndex(list.index).objectReferenceValue;
                        if (obj != null)
                        {
                            DestroyImmediate((obj as Component)?.gameObject);
                        }

                        var lastArraySize = roles.arraySize;
                        roles.DeleteArrayElementAtIndex(list.index);
                        if (lastArraySize == roles.arraySize)
                            roles.DeleteArrayElementAtIndex(list.index);

                        RemoveInspector(_roleInspectors, list.index);

                        FindIssues();
                    },
                };

                _playersList = new ReorderableList(serializedObject, players)
                {
                    drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Players"),
                    elementHeightCallback = index =>
                        GetInspector(_playerInspectors, index).GetFieldHeight(players.GetArrayElementAtIndex(index)) +
                        ElementPadding * 2,
                    drawElementCallback = (rect, index, _, _) =>
                    {
                        rect.y += ElementPadding;
                        rect.xMin += FoldoutMargin;
                        var element = players.GetArrayElementAtIndex(index);

                        var label = GetPlayerLabel(element.objectReferenceValue as RolePlayerData, index);

                        if (GetInspector(_playerInspectors, index).DrawField(rect, element, label))
                            _refreshPending = true;
                    },
                    onAddDropdownCallback = (rect, _) =>
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("Add and assign generated RolePlayerData"), false, () =>
                        {
                            GeneratePlayer(players);

                            // Auto-expand element
                            GetInspector(_playerInspectors, players.arraySize - 1).Expanded = true;

                            FindIssues();
                        });

                        menu.AddItem(new GUIContent("Add empty element"), false, () =>
                        {
                            ++players.arraySize;
                            players.GetArrayElementAtIndex(players.arraySize - 1).objectReferenceValue = null;
                            players.serializedObject.ApplyModifiedProperties();

                            FindIssues();
                        });

                        menu.DropDown(rect);
                    },
                    onRemoveCallback = list =>
                    {
                        var obj = players.GetArrayElementAtIndex(list.index).objectReferenceValue;
                        if (obj != null)
                        {
                            DestroyImmediate((obj as Component)?.gameObject);
                        }

                        var lastArraySize = players.arraySize;
                        players.DeleteArrayElementAtIndex(list.index);
                        if (lastArraySize == players.arraySize)
                            players.DeleteArrayElementAtIndex(list.index);

                        RemoveInspector(_playerInspectors, list.index);

                        FindIssues();
                    }
                };
            }

            _rolesList.DoLayoutList();
            EditorGUILayout.Space();
            _playersList.DoLayoutList();

            if (serializedObject.ApplyModifiedProperties())
                FindIssues();

            // Renaming GameObjects on every keystroke makes editing sluggish, so wait until text editing ends.
            if (_refreshPending && !EditorGUIUtility.editingTextField)
                Refresh();
        }

        private void Refresh()
        {
            _refreshPending = false;
            FindIssues();

            var roles = serializedObject.FindProperty("availableRoles");
            for (var i = 0; i < roles.arraySize; i++)
            {
                var role = roles.GetArrayElementAtIndex(i).objectReferenceValue as RoleData;
                if (role != null && role.gameObject.name != role.RoleName)
                    role.gameObject.name = role.RoleName;
            }

            var players = serializedObject.FindProperty("players");
            for (var i = 0; i < players.arraySize; i++)
            {
                var player = players.GetArrayElementAtIndex(i).objectReferenceValue as RolePlayerData;
                if (player != null && player.gameObject.name != player.DisplayName)
                    player.gameObject.name = player.DisplayName;
            }
        }

        /// <summary>
        /// Lets the role element label be dragged like an object, e.g. onto a player's role field.
        /// </summary>
        /// <remarks>
        /// Must be called before ReorderableList handles the event (i.e. from drawElementCallback),
        /// so the drag starts as an object drag instead of reordering.
        /// Reordering is still available from the drag handle.
        /// </remarks>
        private void HandleRoleDrag(Rect labelRect, RoleData role, int index)
        {
            var e = Event.current;

            // rawType, since ReorderableList may have already used these events
            if (e.rawType == EventType.MouseUp)
            {
                _roleDragIndex = -1;
                return;
            }

            if (e.rawType == EventType.MouseDown)
            {
                if (e.button == 0 && role != null && labelRect.Contains(e.mousePosition))
                    _roleDragIndex = index;
                else if (_roleDragIndex == index)
                    _roleDragIndex = -1;
                return;
            }

            if (e.type != EventType.MouseDrag || _roleDragIndex != index || role == null)
                return;

            _roleDragIndex = -1;
            GUIUtility.hotControl = 0;
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = new UnityEngine.Object[] { role };
            DragAndDrop.StartDrag(role.RoleName);
            e.Use();
        }

        private static GUIContent GetRoleLabel(RoleData role, int index)
        {
            var roleName = role != null && !string.IsNullOrEmpty(role.RoleName) ? role.RoleName : $"Element {index}";
            return new GUIContent(index == 0 ? $"{roleName} (Default)" : roleName);
        }

        private static GUIContent GetPlayerLabel(RolePlayerData player, int index)
        {
            if (player == null)
                return new GUIContent($"Element {index}");

            var displayName = !string.IsNullOrEmpty(player.DisplayName) ? player.DisplayName : $"Element {index}";
            var roleNames = player.Roles == null
                ? Array.Empty<string>()
                : player.Roles.Where(role => role != null).Select(role => role.RoleName).ToArray();

            return new GUIContent(roleNames.Length != 0
                ? $"{displayName} ({string.Join(", ", roleNames)})"
                : $"{displayName} (No Roles)");
        }

        private static EmbeddedInspector GetInspector(List<EmbeddedInspector> inspectors, int index)
        {
            while (inspectors.Count <= index)
                inspectors.Add(new EmbeddedInspector());

            return inspectors[index];
        }

        private static void RemoveInspector(List<EmbeddedInspector> inspectors, int index)
        {
            if (index >= inspectors.Count)
                return;

            inspectors[index].Dispose();
            inspectors.RemoveAt(index);
        }

        private static RoleData GenerateRole(SerializedProperty roles)
        {
            // Generate new RoleData GameObject
            var go = new GameObject($"GeneratedRole-{roles.arraySize}");
            var roleData = go.AddUdonSharpComponent<RoleData>();
            var serializedRoleData = new SerializedObject(roleData);

            serializedRoleData.FindProperty("roleName").stringValue = go.name;
            serializedRoleData.ApplyModifiedProperties();

            // Set parent to RoleManager/Roles
            var roleManagerTransform = ((RoleManager)roles.serializedObject.targetObject).transform;
            var rolesParent = roleManagerTransform.Find("Roles");
            if (rolesParent == null)
            {
                NewbieCommonsEditorUtil.Log("Creating Roles parent", roleManagerTransform);
                rolesParent = new GameObject("Roles").transform;
                rolesParent.SetParent(roleManagerTransform);
            }

            go.transform.SetParent(rolesParent);

            // Add generated RoleData to roles array
            ++roles.arraySize;
            var index = roles.arraySize - 1;
            var element = roles.GetArrayElementAtIndex(index);

            element.objectReferenceValue = roleData;
            element.serializedObject.ApplyModifiedProperties();

            NewbieCommonsEditorUtil.Log($"Created new role `{roleData.RoleName}`", roleData);
            return roleData;
        }

        private static RolePlayerData GeneratePlayer(SerializedProperty players)
        {
            // Generate new RolePlayerData GameObject
            var go = new GameObject($"GeneratedPlayer-{players.arraySize}");
            var playerData = go.AddUdonSharpComponent<RolePlayerData>();
            var serializedPlayerData = new SerializedObject(playerData);

            serializedPlayerData.FindProperty("displayName").stringValue = go.name;
            serializedPlayerData.ApplyModifiedProperties();

            // Set parent to RoleManager/Players
            var roleManagerTransform = ((RoleManager)players.serializedObject.targetObject).transform;
            var playersParent = roleManagerTransform.Find("Players");
            if (playersParent == null)
            {
                NewbieCommonsEditorUtil.Log("Creating Players parent", roleManagerTransform);
                playersParent = new GameObject("Players").transform;
                playersParent.SetParent(roleManagerTransform);
            }

            go.transform.SetParent(playersParent);

            // Add generated RolePlayerData to roles array
            ++players.arraySize;
            var index = players.arraySize - 1;
            var element = players.GetArrayElementAtIndex(index);

            element.objectReferenceValue = playerData;
            element.serializedObject.ApplyModifiedProperties();

            NewbieCommonsEditorUtil.Log($"Created new role player data `{playerData.DisplayName}`", playerData);
            return playerData;
        }

        private bool DrawIssues()
        {
            if (_issues.Count == 0)
                return true;

            foreach (var issue in _issues)
                issue.HelpBoxWithButton();

            return false;
        }

        private void FindIssues()
        {
            _issues = new List<Issue>();

            if (serializedObject.FindProperty("availableRoles").arraySize == 0)
            {
                _issues.Add(new Issue(
                    "No available roles assigned will cause crash at runtime.\nPlease add default role!",
                    MessageType.Error,
                    () =>
                    {
                        AutoFixNoDefaultRoleDefined(serializedObject);
                        FindIssues();
                    }
                ));
            }

            if (HasNullInProperties(serializedObject))
            {
                _issues.Add(new Issue(
                    "Having 'None' in setting will cause issues at runtime.\nPlease assign valid object!",
                    MessageType.Error,
                    () =>
                    {
                        AutoFixNullProperty(serializedObject);
                        FindIssues();
                    }
                ));
            }

            if (HasEmptyRolePlayer(serializedObject))
            {
                _issues.Add(new Issue(
                    "RolePlayerData with no role assigned will cause crash at runtime.\nPlease assign valid roles!",
                    MessageType.Error,
                    () =>
                    {
                        AutoFixEmptyRoleAssignedForPlayer(serializedObject);
                        FindIssues();
                    }
                ));
            }

            if (HasDuplicatedDisplayName(serializedObject))
            {
                _issues.Add(new Issue(
                    "There is RolePlayerData with same display name assigned.\nThis may result in confusing behaviour!",
                    MessageType.Warning
                ));
            }

            if (HasDuplicatedRoleName(serializedObject))
            {
                _issues.Add(new Issue(
                    "There is RoleData with same name assigned.\nThis may result in confusing behaviour!",
                    MessageType.Warning
                ));
            }
        }

        private static void AutoFixNullProperty(SerializedObject so)
        {
            var rolesRemoved = RemoveNullsInArrayProperty(so.FindProperty("availableRoles"));
            var playersRemoved = RemoveNullsInArrayProperty(so.FindProperty("players"));

            NewbieCommonsEditorUtil.Log(
                $"Stripped {rolesRemoved} role elements, {playersRemoved} player elements for being null");
        }

        private static void AutoFixEmptyRoleAssignedForPlayer(SerializedObject so)
        {
            var roles = so.FindProperty("availableRoles");
            if (roles.arraySize == 0)
                throw new ArgumentException("Default role does not exist. cannot auto fix!");
            var defaultRole = roles.GetArrayElementAtIndex(0).objectReferenceValue;

            var players = so.FindProperty("players");
            for (var i = 0; i < players.arraySize; i++)
            {
                var element = players.GetArrayElementAtIndex(i);
                var soElement = new SerializedObject(element.objectReferenceValue);
                var playerRoles = soElement.FindProperty("roles");
                RemoveNullsInArrayProperty(playerRoles);
                if (playerRoles.arraySize == 0)
                {
                    ++playerRoles.arraySize;
                    var roleElement = playerRoles.GetArrayElementAtIndex(0);
                    roleElement.objectReferenceValue = defaultRole;
                    NewbieCommonsEditorUtil.Log(
                        $"Assigned default role to {(element.objectReferenceValue as Component)?.name}");
                    soElement.ApplyModifiedProperties();
                }
            }
        }

        private static void AutoFixNoDefaultRoleDefined(SerializedObject so)
        {
            var roles = so.FindProperty("availableRoles");
            if (roles.arraySize > 0)
                throw new ArgumentException("Default role already exists");

            GenerateRole(roles);
        }

        private static bool HasDuplicatedDisplayName(SerializedObject so)
        {
            var players = so.FindProperty("players");
            var seenDisplayNames = new List<string>();
            for (int i = 0; i < players.arraySize; i++)
            {
                var element = players.GetArrayElementAtIndex(i);
                var objRef = element.objectReferenceValue;
                if (objRef == null)
                    continue;

                var playerData = objRef as RolePlayerData;
                if (playerData == null)
                    continue;

                if (seenDisplayNames.Contains(playerData.DisplayName))
                    return true;

                seenDisplayNames.Add(playerData.DisplayName);
            }

            return false;
        }

        private static bool HasDuplicatedRoleName(SerializedObject so)
        {
            var roles = so.FindProperty("availableRoles");
            var seenRoleNames = new List<string>();
            for (int i = 0; i < roles.arraySize; i++)
            {
                var element = roles.GetArrayElementAtIndex(i);
                var objRef = element.objectReferenceValue;
                if (objRef == null)
                    continue;

                var roleData = objRef as RoleData;
                if (roleData == null)
                    continue;

                if (seenRoleNames.Contains(roleData.RoleName))
                    return true;

                seenRoleNames.Add(roleData.RoleName);
            }

            return false;
        }

        private static bool HasEmptyRolePlayer(SerializedObject so)
        {
            var players = so.FindProperty("players");
            for (int i = 0; i < players.arraySize; i++)
            {
                var element = players.GetArrayElementAtIndex(i);
                var objRef = element.objectReferenceValue;
                if (objRef == null)
                    continue;

                var playerData = objRef as RolePlayerData;
                if (playerData == null)
                    continue;

                if (playerData.Roles.Length == 0)
                    return true;

                if (playerData.Roles[0] == null)
                    return true;
            }

            return false;
        }

        private static bool HasNullInProperties(SerializedObject so)
        {
            var roles = so.FindProperty("availableRoles");
            var players = so.FindProperty("players");

            return HasNullInArrayProperty(roles) || HasNullInArrayProperty(players);
        }

        private static bool HasNullInArrayProperty(SerializedProperty arrayProperty)
        {
            if (!arrayProperty.isArray) throw new ArgumentException("Non-array property was provided");
            for (var i = 0; i < arrayProperty.arraySize; i++)
            {
                var element = arrayProperty.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue == null)
                    return true;
            }

            return false;
        }

        private static int RemoveNullsInArrayProperty(SerializedProperty arrayProperty)
        {
            if (!arrayProperty.isArray) throw new ArgumentException("Non-array property was provided");
            var removed = 0;
            for (var i = 0; i < arrayProperty.arraySize; i++)
            {
                var element = arrayProperty.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue != null)
                    continue;

                var lastSize = arrayProperty.arraySize;
                arrayProperty.DeleteArrayElementAtIndex(i);
                if (arrayProperty.arraySize == lastSize)
                    arrayProperty.DeleteArrayElementAtIndex(i);

                --i;
                ++removed;
            }

            return removed;
        }

        public static bool DoPreBuildCheck()
        {
            var roleManagers = FindObjectsOfType<RoleManager>();
            if (roleManagers.Length == 0)
                return true;

            if (roleManagers.Length > 1)
            {
                foreach (var r in roleManagers)
                {
                    NewbieCommonsEditorUtil.Log(
                        $"Found RoleManager at {VRC.Core.ExtensionMethods.GetHierarchyPath(r.transform)}",
                        r
                    );
                }

                if (!EditorUtility.DisplayDialog(
                        "RoleManager Pre Build Check",
                        "Multiple RoleManagers found in scene,\n" +
                        "This may cause issues since only one of them will be used for role resolving.\n" +
                        "Are you sure you want to continue?",
                        "Yes", "Cancel"
                    ))
                    return false;
            }

            foreach (var roleManager in roleManagers)
            {
                var so = new SerializedObject(roleManager);
                var title = roleManagers.Length == 0
                    ? "RoleManager Pre Build Check"
                    : $"RoleManager Pre Build Check ({VRC.Core.ExtensionMethods.GetHierarchyPath(roleManager.transform)})";
                if (HasNullInProperties(so))
                {
                    if (!EditorUtility.DisplayDialog(
                            title,
                            "Having nulls in properties will cause crashes runtime.\n" +
                            "This issue needs to be fixed before continuing!",
                            "Try Auto Fix", "Cancel"
                        ))
                        return false;

                    AutoFixNullProperty(so);
                }

                if (so.FindProperty("availableRoles").arraySize == 0)
                {
                    if (!EditorUtility.DisplayDialog(
                            title,
                            "No default roles assigned will cause crashes runtime.\n" +
                            "This issue needs to be fixed before continuing!",
                            "Try Auto Fix", "Cancel"
                        ))
                        return false;

                    AutoFixEmptyRoleAssignedForPlayer(so);
                }

                if (HasEmptyRolePlayer(so))
                {
                    if (!EditorUtility.DisplayDialog(
                            title,
                            "Having empty roles assigned to player will cause crashes runtime.\n" +
                            "This issue needs to be fixed before continuing!",
                            "Try Auto Fix", "Cancel"
                        ))
                        return false;

                    AutoFixEmptyRoleAssignedForPlayer(so);
                }
            }

            return true;
        }
    }
}