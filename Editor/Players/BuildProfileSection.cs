using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Adds the Content section to the Build Profiles window, where a player's linked content is edited. Unity offers
    /// such sections only to its own packages, so this registers ours through five internal members, checked for their
    /// exact shape each time scripts load. Any mismatch leaves Unity untouched, logs one warning, and switches the
    /// package to editing links from the content profiles instead (<see cref="IsAvailable"/>); the links are stored the
    /// same way in both cases.
    /// </summary>
    internal static partial class BuildProfileSection
    {
        private const string k_ListType = "UnityEditor.Build.Profile.Handlers.AddSettingsDataProvider";
        private const string k_ListField = "s_GenericSettingProviders";
        private const string k_ProviderType = "UnityEditor.Build.Profile.Elements.ScriptableObjectSettingsProvider`1";
        private const string k_SettingsType = "settingsType";
        private const string k_PackageProviders = "UnityEditor.Build.Profile.PackageSettingsProvider";

        private static bool s_Checked;
        private static bool s_Available;
        private static IList s_List;
        private static object s_Entry;

        /// <summary>
        /// True when the Build Profiles window shows the Content section; false when links are edited from the content
        /// profiles. Read lazily, so code running before the section is registered still gets the right answer.
        /// </summary>
        public static bool IsAvailable
        {
            get
            {
                if (!s_Checked)
                {
                    Install();
                }

                return s_Available;
            }
        }

        [OnCodeLoaded]
        private static void Install()
        {
            if (s_Checked)
            {
                return;
            }

            s_Checked = true;
            string problem = TryInstall();
            if (problem != null)
            {
                Debug.LogWarning($"Content Toolchain: the Build Profiles window can't show the Content section in this Unity version ({problem}). Link content to players from each content profile's Inspector instead.");
            }
        }

        [OnCodeUnloading]
        private static void Uninstall()
        {
            if (s_List != null && s_Entry != null)
            {
                s_List.Remove(s_Entry);
            }

            s_List = null;
            s_Entry = null;
            s_Available = false;
            s_Checked = false;
        }

        // Null when the section was registered; otherwise what didn't match.
        private static string TryInstall()
        {
            try
            {
                Assembly module = typeof(BuildProfileSettingsProvider).Assembly;
                Type listType = module.GetType(k_ListType);
                FieldInfo listField = listType?.GetField(k_ListField, BindingFlags.Static | BindingFlags.NonPublic);
                Type providerDefinition = module.GetType(k_ProviderType);
                PropertyInfo settingsType = typeof(BuildProfileSettingsProvider).GetProperty(k_SettingsType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (listField == null || providerDefinition == null || settingsType == null || settingsType.PropertyType != typeof(Type) || settingsType.GetSetMethod(true) == null)
                {
                    return "a member is missing";
                }

                Type providerType = providerDefinition.MakeGenericType(typeof(ContentPlayerLink));
                Type element = listField.FieldType.IsGenericType ? listField.FieldType.GetGenericArguments()[0] : null;
                ConstructorInfo constructor = providerType.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(BuildProfileSettingsProvider) }, null);
                if (element == null || !element.IsAssignableFrom(providerType) || constructor == null)
                {
                    return "a member has another shape";
                }

                // Unity builds the list when the window first needs it, from its packages' providers; build it the same way.
                RuntimeHelpers.RunClassConstructor(listType.TypeHandle);
                if (listField.GetValue(null) == null)
                {
                    MethodInfo get = module.GetType(k_PackageProviders)?.GetMethod("Get", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    if (get == null || !typeof(IEnumerable<BuildProfileSettingsProvider>).IsAssignableFrom(get.ReturnType))
                    {
                        return "the section list can't be built";
                    }

                    var built = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element));
                    foreach (BuildProfileSettingsProvider package in (IEnumerable<BuildProfileSettingsProvider>)get.Invoke(null, null))
                    {
                        var type = (Type)settingsType.GetValue(package);
                        if (type != null && typeof(ScriptableObject).IsAssignableFrom(type))
                        {
                            built.Add(Activator.CreateInstance(providerDefinition.MakeGenericType(type), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { package }, null));
                        }
                    }

                    listField.SetValue(null, built);
                }

                if (!(listField.GetValue(null) is IList list))
                {
                    return "the section list doesn't exist";
                }

                var info = new BuildProfileSettingsProvider("Content")
                {
                    tooltip = "The content profiles this player builds and ships, and its Content Toolchain runtime settings.",
                    hasCustomEditor = true,
                    canAddSetting = profile => profile != null && AssetDatabase.Contains(profile),
                };
                settingsType.SetValue(info, typeof(ContentPlayerLink));
                object entry = constructor.Invoke(new object[] { info });
                list.Add(entry);
                if (!list.Contains(entry))
                {
                    return "the section wasn't added";
                }

                s_List = list;
                s_Entry = entry;
                s_Available = true;
                return null;
            }
            catch (Exception exception)
            {
                return exception.GetType().Name + ": " + exception.Message;
            }
        }
    }
}
