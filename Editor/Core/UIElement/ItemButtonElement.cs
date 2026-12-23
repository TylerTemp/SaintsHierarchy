using SaintsHierarchy.Editor.Core.Utils;
using UnityEngine.UIElements;

namespace SaintsHierarchy.Editor.Core.UIElement
{
#if UNITY_6000_0_OR_NEWER
    [UxmlElement]
#endif
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class ItemButtonElement: VisualElement
    {
#if !UNITY_6000_0_OR_NEWER
        public new class UxmlFactory : UxmlFactory<ItemButtonElement, UxmlTraits> { }
#endif

        private static VisualTreeAsset _template;
        public readonly Button Button;

        public ItemButtonElement()
        {
            _template ??= Util.LoadResource<VisualTreeAsset>("UIToolkit/ItemButton.uxml");
            TemplateContainer root = _template.CloneTree();
            Add(root);
            Button = root.Q<Button>();
        }

        public void SetSelected(bool selected)
        {
            const string className = "ItemButtonSelected";
            if (selected)
            {
                Button.AddToClassList(className);
            }
            else
            {
                Button.RemoveFromClassList(className);
            }
        }
    }
}
