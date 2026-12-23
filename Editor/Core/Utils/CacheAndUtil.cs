using System.Collections.Generic;
using SaintsHierarchy.Editor.Core.Draw;

namespace SaintsHierarchy.Editor.Core.Utils
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class CacheAndUtil
    {
        private static RichTextDrawer _richTextDrawer;

        public static RichTextDrawer GetCachedRichTextDrawer()
        {
            _richTextDrawer ??= new RichTextDrawer();

            return _richTextDrawer;
        }

        public static readonly Dictionary<string, IReadOnlyList<RichTextChunk>> ParsedXmlCache = new Dictionary<string, IReadOnlyList<RichTextChunk>>();

    }
}
