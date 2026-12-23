using System;

namespace SaintsHierarchy.Editor.Core
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class HierarchyEditorEvents
    {
        public static event Action InitializeRequested;
        public static event Action ReloadAllScenesRequested;

        public static void RequestInitialize() => InitializeRequested?.Invoke();
        public static void RequestReloadAllScenes() => ReloadAllScenesRequested?.Invoke();
    }
}
