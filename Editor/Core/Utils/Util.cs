#if (WWISE_2024_OR_LATER || WWISE_2023_OR_LATER || WWISE_2022_OR_LATER || WWISE_2021_OR_LATER || WWISE_2020_OR_LATER || WWISE_2019_OR_LATER || WWISE_2018_OR_LATER || WWISE_2017_OR_LATER || WWISE_2016_OR_LATER || SAINTSFIELD_WWISE) && !SAINTSFIELD_WWISE_DISABLE
#define SAINTSHIERARCHY_WWISE
#endif

#if (!UNITY_6000_6_OR_NEWER || SAINTSHIERARCHY_LEGACY) && !SAINTSHIERARCHY_NEW
#define SAINTSHIERARCHY_USE_LEGACY
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SaintsHierarchy.Editor.Core.Config;
using SaintsHierarchy.Editor.Core.Draw;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SaintsHierarchy.Editor.Core.Utils
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class Util
    {
        private static readonly string[] ResourceSearchFolder = {
            "Assets/Editor Default Resources/SaintsHierarchy",
            // this is readonly, put it to last so user can easily override it
            "Packages/today.comes.saintshierarchy/Editor/Editor Default Resources/SaintsHierarchy", // Unity UPM
#if SAINTSHIERARCHY_SAINTSFIELD
            "Assets/Editor Default Resources/SaintsField",
            "Assets/SaintsField/Editor/Editor Default Resources/SaintsField",  // unitypackage
            // this is readonly, put it to last so user  can easily override it
            "Packages/today.comes.saintsfield/Editor/Editor Default Resources/SaintsField", // Unity UPM
#endif
        };

        public static T LoadResource<T>(string resourcePath) where T: Object
        {
            foreach (T each in ResourceSearchFolder
                         .Select(resourceFolder => AssetDatabase.LoadAssetAtPath<T>($"{resourceFolder}/{resourcePath}")))
            {
                // ReSharper disable once Unity.PerformanceCriticalCodeNullComparison
                if(each != null)
                {
                    return each;
                }
            }

            T result = EditorGUIUtility.Load(resourcePath) as T;

            if (typeof(T) == typeof(Texture2D))
            {
                if (!result)
                {
                    Texture2D r = null;
                    using(new DisableUnityLogScoop())
                    {
                        try
                        {
                            r = EditorGUIUtility.IconContent(resourcePath).image as Texture2D;
                        }
                        catch (Exception)
                        {
                            // ignore
                        }
                    }
                    if (r)
                    {
                        result = r as T;
                    }
                }
            }

            if (result == null)
            {
#if SAINTSHIERARCHY_DEBUG
                Debug.LogWarning($"{resourcePath} not found in {string.Join(", ", ResourceSearchFolder)}");
#endif
                return null;
            }
            // Debug.Assert(result, $"{resourcePath} not found in {string.Join(", ", ResourceSearchFolder)}");
            return result;
        }

        private static SaintsHierarchyConfig _config;

        public static void OpenTagManager()
        {
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset");
        }

        public static void PopupConfig(Rect worldBound, GameObject go, GameObjectConfig goConfig)
        {
            PopupWindow.Show(worldBound, new GameObjectConfigPopup(go, goConfig));
        }

        public static GameObject GetPrefabSubGameObject(string prefabPath, GameObject go)
        {
            string absPath = string.Join("/", GetAbsPath(go.transform).Skip(1));
            // Debug.Log($"popup absPath: {absPath} for {go.name}");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject newGo;
            // ReSharper disable once ConvertIfStatementToConditionalTernaryExpression
            if (absPath == "")
            {
                newGo = prefab;
            }
            else
            {
                // Debug.Log(prefab.name);
                // Debug.Log(prefab.transform);
                Transform reTarget = prefab.transform.Find(absPath);
                if (reTarget == null)
                {
                    return null;
                }
                newGo = reTarget.gameObject;
            }
            Debug.Assert(newGo != null, absPath);
            return newGo;
        }

        private static IReadOnlyList<string> GetAbsPath(Transform trans)
        {
            List<string> names = new List<string>();

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            GameObject prefabContentsRoot =
                stage != null ? stage.prefabContentsRoot : null;


            Transform current = trans;
            while (current != null)
            {
                // Debug.Log($"add {current.name}");
                names.Insert(0, current.name);

                if (stage != null &&
                    current.gameObject.scene == stage.scene &&
                    current.gameObject == prefabContentsRoot)
                {
                    break;
                }

                current = current.parent;

            }
            // Debug.Log($"names={string.Join("/",  names)}");
            return names;
        }

        public static string GlobalObjectIdNormString(GlobalObjectId goId)
        {
            string goIdStringRaw = goId.ToString();
            string[] goIdSplit = goIdStringRaw.Split('-');
            goIdSplit[1] = "1";
            // goIdSplit[4] = "0";
            return string.Join('-', goIdSplit);
        }

        private static readonly Dictionary<Type, IReadOnlyList<RenderTargetInfo>> CacheRenderTargetInfos =
            new Dictionary<Type, IReadOnlyList<RenderTargetInfo>>();

        public static IReadOnlyList<RenderTargetInfo> GetRenderTargetInfos(Component component)
        {
            if (component == null)
            {
                return Array.Empty<RenderTargetInfo>();
            }

            Type type = component.GetType();
            if (CacheRenderTargetInfos.TryGetValue(type, out IReadOnlyList<RenderTargetInfo> cached))
            {
                return cached;
            }

            List<Type> types = ReflectUtils.GetSelfAndBaseTypesFromType(type);
            types.Reverse();

            List<RenderTargetInfo> results = new List<RenderTargetInfo>();

            for (int inherentDepth = 0; inherentDepth < types.Count; inherentDepth++)
            {
                Type systemType = types[inherentDepth];
                MemberInfo[] members = systemType
                    .GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic |
                                BindingFlags.Public | BindingFlags.DeclaredOnly);
                IOrderedEnumerable<MemberInfo> memberLis =
                    members.OrderBy(memberInfo => memberInfo.MetadataToken);

                foreach (MemberInfo memberInfo in memberLis)
                {
                    Attribute[] allAttributes = memberInfo.GetCustomAttributes().ToArray();
                    foreach (Attribute attribute in allAttributes)
                    {
                        if (attribute is IHierarchyAttribute hierarchyAttribute)
                        {
                            MemberType memberType;
                            switch (memberInfo)
                            {
                                case FieldInfo _:
                                    memberType = MemberType.Field;
                                    break;
                                case PropertyInfo _:
                                    memberType = MemberType.Property;
                                    break;
                                case MethodInfo _:
                                    memberType = MemberType.Method;
                                    break;
                                default:
                                    continue;
                            }

                            RenderTargetInfo renderTargetInfo = new RenderTargetInfo(component, hierarchyAttribute, memberType,
                                memberInfo, inherentDepth);
                            results.Add(renderTargetInfo);
                        }
                    }
                }
            }
            return CacheRenderTargetInfos[type] = results;
        }

        public static (string error, T result) GetOf<T>(string by, T defaultValue, SerializedProperty property, MemberInfo memberInfo, object target, IReadOnlyList<object> overrideParams)
        {
            if (by.StartsWith(":"))
            {
                // ReSharper disable once ReplaceSubstringWithRangeIndexer
                return GetOfStatic(by.Substring(1), defaultValue, property, memberInfo, target, overrideParams);
            }

            if (target == null)
            {
                return ("Target is null", defaultValue);
            }

            return by.Contains(".")
                ? AccGetOf(by, defaultValue, property, target, overrideParams)
                : FlatGetOf(by, defaultValue, property, memberInfo, target, overrideParams);
        }

        private static (string error, T result) GetOfStatic<T>(string nameSpaceAndName, T defaultValue, SerializedProperty property, MemberInfo memberInfo, object target, IReadOnlyList<object> overrideParams)
        {
            List<string> split = new List<string>(nameSpaceAndName.Split('.'));
            int totalLength = split.Count;
            if (totalLength == 0)
            {
                return ($"Static/Const callback must be in form of `Namespace.ClassName.FieldNameOrMethodName` or `ClassName.FieldNameOrMethodName`, get {nameSpaceAndName}", defaultValue);
            }

            bool fullSearch = totalLength > 1;
            // Debug.Log(totalLength);
            if (totalLength == 1)
            {
                split.Insert(0, target.GetType().Name);
                totalLength = 2;
            }

            string fieldOrMethod = split[totalLength - 1];
            split.RemoveAt(totalLength - 1);
            Type type = null;
            if(target != null)
            {
                Assembly assembly = target.GetType().Assembly;
                type = FindTypeInAssembly(assembly, split);
            }
            if (type == null && fullSearch)
            {

                IReadOnlyList<Assembly> assemblies =
#if UNITY_6000_4_OR_NEWER
                    UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()
#else
                    AppDomain.CurrentDomain.GetAssemblies()
#endif
                ;

                foreach (Assembly searchAssembly in assemblies)
                {
                    type = FindTypeInAssembly(searchAssembly, split);
                    if (type != null)
                    {
                        break;
                    }
                }
            }
            if (type == null)
            {
                return ($"type name `{string.Join(".", split)}` not found", defaultValue);
            }

            const BindingFlags bindAttr = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public |
                                          BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy;

            FieldInfo fieldInfo = type.GetField(fieldOrMethod, bindAttr);
            if (fieldInfo != null)
            {
                object genResult;
                try
                {
                    genResult = fieldInfo.GetValue(null);
                }
                catch (Exception e)
                {
                    // _error = e.Message;
#if SAINTSFIELD_DEBUG
                    Debug.LogException(e);
#endif
                    return (e.Message, defaultValue);
                }

                return ConvertTo(genResult, defaultValue);
            }

            PropertyInfo propertyInfo = type.GetProperty(fieldOrMethod, bindAttr);
            if (propertyInfo != null)
            {
                object genResult;
                try
                {
                    genResult = propertyInfo.GetValue(null);
                }
                catch (Exception e)
                {
#if SAINTSFIELD_DEBUG
                    Debug.LogException(e);
#endif
                    return (e.Message, defaultValue);
                }

                return ConvertTo(genResult, defaultValue);
            }

            MethodInfo[] methodInfos = type.GetMethods(bindAttr);
            if (methodInfos.Length == 0)
            {
#if SAINTSFIELD_DEBUG
                Debug.LogWarning($"No field, property or method found for {nameSpaceAndName}");
#endif
                return ($"No field, property or method found for {nameSpaceAndName}", defaultValue);
            }

            List<string> errors = new List<string>();
            foreach (MethodInfo methodInfo in methodInfos)
            {
                if(methodInfo.Name == fieldOrMethod)
                {
                    (string error, object returnValue) =
                        InvokeMethodInfo(methodInfo, defaultValue, property, memberInfo, target, overrideParams);
                    if (error == "")
                    {
                        return ConvertTo(returnValue, defaultValue);
                    }

                    errors.Add(error);
                }
            }

            if (errors.Count == 0)
            {
                return ($"No method/field/property {fieldOrMethod} found", defaultValue);
            }

            string finalError = string.Join("\n", errors);

#if SAINTSFIELD_DEBUG
            Debug.LogWarning(finalError);
#endif

            return (finalError, defaultValue);
        }

        private static Type FindTypeInAssembly(Assembly assembly, IReadOnlyList<string> split)
        {
            return split.Count > 1
                ? assembly.GetType(string.Join(".", split), false)
                : assembly.GetTypes().FirstOrDefault(t => t.Name == split[0]);
        }

        private static (string error, T result) AccGetOf<T>(string by, T defaultValue, SerializedProperty property,
            object parent, IReadOnlyList<object> overrideParams)
        {
            string accBy = by;
            // SerializedProperty accProperty = property;
            object accParent = parent;
            if (by.StartsWith("../"))
            {
                string error;
                (error, accBy, accParent) = UpwardWalk(by, property);
                if (error != "")
                {
                    return (error, defaultValue);
                }
            }

            // Don't use this: the memberInfo need to change
            // if (!accBy.Contains("."))
            // {
            //     return FlatGetOf(accBy, defaultValue, property, memberInfo, accParent);
            // }

            // Debug.Log($"looking for {accBy} in {accParent}");

            // MemberInfo accMemberInfo = memberInfo;
            (string error, T result) thisResult = ("No Attributes", defaultValue);

            foreach (string attrName in accBy.Split('.'))
            {
                MemberInfo accMemberInfo = null;
                foreach (Type type in ReflectUtils.GetSelfAndBaseTypesFromInstance(accParent))
                {
                    MemberInfo[] members = type.GetMember(attrName,
                        BindingFlags.Public | BindingFlags.NonPublic |
                        BindingFlags.Instance | BindingFlags.Static |
                        BindingFlags.FlattenHierarchy);
                    if (members.Length <= 0)
                    {
                        continue;
                    }
                    accMemberInfo = members[0];
                    break;
                }

                thisResult = FlatGetOf(attrName, defaultValue, property, accMemberInfo, accParent, overrideParams);
                // Debug.Log($"{attrName} = {thisResult.result}({thisResult.error})");
                if (thisResult.error != "")
                {
                    return thisResult;
                }
                accParent = thisResult.result;
            }
            return thisResult;

        }

        private static (string error, T result) FlatGetOf<T>(string by, T defaultValue, SerializedProperty property, MemberInfo memberInfo, object target, IReadOnlyList<object> overrideParams)
        {
            if (by.StartsWith(":"))
            {
                // ReSharper disable once ReplaceSubstringWithRangeIndexer
                return GetOfStatic(by.Substring(1), defaultValue, property, memberInfo, target, overrideParams);
            }

            if (target == null)
            {
                return ("Target is null", defaultValue);
            }

            foreach (Type type in ReflectUtils.GetSelfAndBaseTypesFromInstance(target))
            {
                ReflectUtils.GetPropType getPropType;
                object fieldOrMethodInfo;
                try
                {
                    (getPropType, fieldOrMethodInfo) = ReflectUtils.GetProp(type, by);
                }
                catch (AmbiguousMatchException)
                {
                    List<MethodInfo> methodInfos = new List<MethodInfo>();
                    foreach (MethodInfo methodInfo in type.GetMethods(ReflectUtils.FindTargetBindAttr))
                    {
                        if (methodInfo.Name == by)
                        {
                            methodInfos.Add(methodInfo);
                            (string methodError, object methodReturnValue) = InvokeMethodInfo(methodInfo, defaultValue, property, memberInfo, target, overrideParams);
                            if (methodError == "")
                            {
                                return ConvertTo(methodReturnValue, defaultValue);
                            }
                        }
                    }
                    return ($"All method failed to match the signature: {string.Join("; ", methodInfos.Select(eachMethod => $"({string.Join(", ", eachMethod.GetParameters().Select(each => $"{each.ParameterType} {each.Name}{(each.HasDefaultValue? $"={each.DefaultValue}": "")}"))}) => {eachMethod.ReturnParameter}"))}", defaultValue);
                }

                object genResult;
                switch (getPropType)
                {
                    case ReflectUtils.GetPropType.NotFound:
                        continue;

                    case ReflectUtils.GetPropType.Property:
                        genResult = ((PropertyInfo)fieldOrMethodInfo).GetValue(target);
                        break;
                    case ReflectUtils.GetPropType.Field:
                    {
                        FieldInfo fInfo = (FieldInfo)fieldOrMethodInfo;
                        genResult = fInfo.GetValue(target);
                        // Debug.Log($"{fInfo}/{fInfo.Name}, target={target} genResult={genResult}");
                    }
                        break;
                    case ReflectUtils.GetPropType.Method:
                    {
                        MethodInfo methodInfo = (MethodInfo)fieldOrMethodInfo;

                        (string methodError, object methodReturnValue) = InvokeMethodInfo(methodInfo, defaultValue, property, memberInfo, target, overrideParams);
                        if (methodError != "")
                        {
                            return (methodError, defaultValue);
                        }

                        genResult = methodReturnValue;

                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException(nameof(getPropType), getPropType, null);
                }

                // Debug.Log($"GetOf {genResult}/{genResult?.GetType()}/{genResult==null}");
                return ConvertTo(genResult, defaultValue);
            }

            return ($"No field or method named `{by}` found on `{target}`", defaultValue);
        }

        private static (string error, T result) ConvertTo<T>(object genResult, T defaultValue)
        {
            T finalResult;
            try
            {
                // finalResult = (T)genResult;
                finalResult = (T)Convert.ChangeType(genResult, typeof(T));
            }
            catch (InvalidCastException)
            {
                // Debug.Log($"{genResult}/{genResult.GetType()} -> {typeof(T)}");
                // Debug.LogException(e);
                // return (e.Message, defaultValue);
                if (typeof(T) == typeof(string))
                {
                    finalResult = (T)Convert.ChangeType(genResult == null? "": genResult.ToString(), typeof(T));
                }
                else
                {
                    try
                    {
                        finalResult = (T)genResult;
                    }
                    catch (InvalidCastException e)
                    {
                        Debug.LogException(e);
                        Debug.LogError($"{genResult} -> {typeof(T)}");
                        return (e.Message, defaultValue);
                    }
                }
            }
            catch (FormatException)
            {
                try
                {
                    finalResult = (T)genResult;
                }
                catch (InvalidCastException e)
                {
                    Debug.LogError($"Failed to convert {genResult} to type {typeof(T)}");
                    Debug.LogException(e);
                    return (e.Message, defaultValue);
                }
            }

            return ("", finalResult);
        }

        private static (string error, object returnValue) InvokeMethodInfo(MethodInfo methodInfo, object defaultValue, SerializedProperty property, MemberInfo memberInfo, object target, IReadOnlyList<object> overrideParams)
        {
            object[] passParams;
            if (property == null || memberInfo == null || target == null)
            {
                passParams = Array.Empty<object>();
            }
            else
            {
                (string error, int arrayIndex, object curValue) = GetValue(property, memberInfo, target);
                if (error != "")
                {
                    return (error, defaultValue);
                }

                IReadOnlyList<object> baseParams;
                if (overrideParams != null)
                {
                    baseParams = overrideParams;
                }
                else
                {
                    baseParams = arrayIndex == -1
                        ? new[]
                        {
                            curValue,
                        }
                        : new[]
                        {
                            curValue,
                            arrayIndex,
                        };
                }

                string paramError;
                (paramError, passParams) = ReflectUtils.MethodParamsFill(methodInfo.GetParameters(), baseParams);
                if (paramError != "")
                {
                    return (paramError, null);
                }

#if SAINTSFIELD_DEBUG && SAINTSFIELD_DEBUG_UTIL_GET_OF
                   Debug.Log($"#Util# arrayIndex={arrayIndex}, rawValue={rawValue}, curValue={curValue}, fill={string.Join(",", passParams)}");
#endif
            }

            object genResult;
            try
            {
                genResult = methodInfo.Invoke(target, passParams);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e);
                Debug.Assert(e.InnerException != null);
                return (e.InnerException.Message, defaultValue);
            }
            catch (Exception e)
            {
                // _error = e.Message;
                Debug.LogException(e);
                return (e.Message, defaultValue);
            }

            return ("", genResult);
        }

        private static (string error, int index, object value) GetValue(SerializedProperty property, MemberInfo fieldInfo, object parent)
        {
            int arrayIndex;
            if (property == null)
            {
                arrayIndex = -1;
            }
            else
            {
                try
                {
                    arrayIndex = SerializedUtils.PropertyPathIndex(property.propertyPath);
                }
                catch (NullReferenceException e)
                {
                    return (e.Message, -1, null);
                }
                catch (ObjectDisposedException e)
                {
                    return (e.Message, -1, null);
                }
            }

            return GetValueAtIndex(arrayIndex, fieldInfo, parent);
        }

        private static (string error, int index, object value) GetValueAtIndex(int arrayIndex, MemberInfo fieldInfo, object parent)
        {
            if (fieldInfo == null)
            {
#if SAINTSFIELD_DEBUG
                Debug.LogError($"MemberInfo is null");
#endif
                return ("No MemberInfo given", arrayIndex, null);
            }

            if (parent == null)
            {
                return ("No parent given", arrayIndex, null);
            }

            object rawValue;
            if (fieldInfo.MemberType == MemberTypes.Field)
            {
                rawValue = ((FieldInfo)fieldInfo).GetValue(parent);
            }
            else if (fieldInfo.MemberType == MemberTypes.Property)
            {
                rawValue = ((PropertyInfo)fieldInfo).GetValue(parent);
            }
            else
            {
                return ($"Unable to get value from {fieldInfo} ({fieldInfo.MemberType})", -1, null);
            }

            if (arrayIndex == -1)
            {
                return ("", -1, rawValue);
            }

            // Debug.Log($"get value at {arrayIndex} from rawValue {((IEnumerable)rawValue).Cast<object>().Count()}");
            (string indexError, object indexResult) = GetValueAtIndexFromCollection(rawValue, arrayIndex);
            if (indexError != "")
            {
                return (indexError, -1, null);
            }

            return ("", arrayIndex, indexResult);
        }

        private static (string error, string by, object parent) UpwardWalk(string by, SerializedProperty property)
        {
            Debug.Assert(by.StartsWith("../"));
            string[] split = by.Split("../");

            int splitCount = split.Length;

            int upWalkCount = splitCount - 1;
            string leftBy = split[splitCount - 1];

            string originPath = property.propertyPath;
            string[] propPaths = originPath.Split('.');
            (bool arrayTrim, string[] propPathSegments) = SerializedUtils.TrimEndArray(propPaths);
            if (arrayTrim)
            {
                propPaths = propPathSegments;
            }

            IReadOnlyList<(SerializedUtils.FieldOrProp fieldOrProp, object parent)> walkable = SerializedUtils.GetFieldInfoAndParentListByPathSegments(property.serializedObject.targetObject, propPaths);
            if (walkable.Count < upWalkCount - 1)  // skip self
            {
                return (
                    $"Can not walk upward for {upWalkCount} steps when only {walkable.Count} parents found: {string.Join(", ", walkable.Select(each => each.parent))}",
                    null, null);
            }

            (SerializedUtils.FieldOrProp _, object walkParent) = walkable[upWalkCount];

            // Debug.Log($"upWalkCount-1={upWalkCount-1}");
            // foreach ((SerializedUtils.FieldOrProp fieldOrProp, object fieldParent)  in walkable)
            // {
            //     Debug.Log($"{fieldOrProp}, {fieldParent}");
            // }

            // return (leftBy parent);

            return ("", leftBy, walkParent);
        }

        public static (string error, object result) GetValueAtIndexFromCollection(object source, int index)
        {
            // ReSharper disable once UseNegatedPatternInIsExpression
            if (!(source is IEnumerable enumerable))
            {
                throw new Exception($"Not a enumerable {source}");
            }

            if (source is Array arr)
            {
                object result;
                try
                {
                    result = arr.GetValue(index);
                }
                catch (IndexOutOfRangeException e)
                {
                    return (e.Message, null);
                }

                return ("", result);
            }
            if (source is IList list)
            {
                object result;
                try
                {
                    result = list[index];
                }
                catch (ArgumentOutOfRangeException e)
                {
                    return (e.Message, null);
                }

                return ("", result);
            }

            // Debug.Log($"start check index in {source}");
            int searchIndex = 0;
            foreach (object result in enumerable.Cast<object>())
            {
                // Debug.Log($"check index {searchIndex} in {source}");
                if(searchIndex == index)
                {
                    return ("", result);
                }

                searchIndex++;
            }

            return ($"Not found index {index} in {source}", null);
        }

        public static string FormatBinary(string formatControl, object value)
        {
            if (value is IFormattable iFormattable)
            {
                try
                {
                    return iFormattable.ToString(formatControl, null);
                }
                catch (Exception)
                {
                    // do nothing
                }
            }

            int bitLength = 0;
            if (formatControl.Length >= 2)
            {
                // ReSharper disable once ReplaceSubstringWithRangeIndexer
                string lengthPart = formatControl.Substring(1);
                // Debug.Log(lengthPart);
                if (!int.TryParse(lengthPart, out bitLength))
                {
                    return "";
                }
            }

            // Debug.Log($"ConvertToBinary {value}/{bitLength}");
            return ConvertToBinary(value, bitLength);
        }

        private static string ConvertToBinary(object value, int bitLength)
        {
            if (value == null)
            {
                return "";
                // throw new ArgumentNullException(nameof(value), "Value cannot be null.");
            }

            long numericValue;

            if (value is int intValue)
            {
                numericValue = intValue;
            }
            else if (value is long longValue)
            {
                numericValue = longValue;
            }
            else if (value is short shortValue)
            {
                numericValue = shortValue;
            }
            else if (value is byte byteValue)
            {
                numericValue = byteValue;
            }
            else if (value is uint uintValue)
            {
                numericValue = uintValue;
            }
            else if (value is ulong ulongValue)
            {
                numericValue = (long)ulongValue;
            }
            else if (value is sbyte sbyteValue)
            {
                numericValue = sbyteValue;
            }
            else if (value is Enum)
            {
                numericValue = Convert.ToInt64(value);
            }
            else
            {
#if SAINTSFIELD_DEBUG
                Debug.LogError($"Unsupported type for binary conversion: {value.GetType()}");
#endif
                return "";
            }

            string binaryString = Convert.ToString(numericValue, 2);

            return bitLength <= 0
                ? binaryString
                : binaryString.PadLeft(bitLength, '0');
        }

        public static IConfig GetUsingConfig()
        {
            bool personalEnabled = PersonalHierarchyConfig.instance.personalEnabled;
            return personalEnabled ? PersonalHierarchyConfig.instance : SaintsHierarchyConfig.instance;
        }

        public static IConfig GetFavoriteConfig()
        {
            return GetUsingConfig().saveFavoritesToProjectConfig
                ? (IConfig)SaintsHierarchyConfig.instance
                : PersonalHierarchyConfig.instance;
        }

        public static (bool found, GameObjectConfig config) GetGameObjectConfig(GameObject go)
        {
            GlobalObjectId goId = GlobalObjectId.GetGlobalObjectIdSlow(go);
            // if (go.name == "PrefabInsideAPrefab")
            // {
            //     Debug.Log($"raw: {goId}");
            // }

            string scenePath;
            try
            {
                scenePath = go.scene.path;
            }
            catch (MissingReferenceException)
            {
                return (false, default);
            }
            // Debug.Log($"scenePath={scenePath}");
            if (string.IsNullOrEmpty(scenePath))
            {
                scenePath = AssetDatabase.GetAssetPath(go);
            }
            string sceneGuid = AssetDatabase.AssetPathToGUID(scenePath);
            string norId = GlobalObjectIdNormString(goId);
            // (bool found, SaintsHierarchyConfig.GameObjectConfig config) = FindConfig(sceneGuid, Utils.GlobalObjectIdNormStringNoPrefabLink(goId));
            // if (go.name == "PrefabInsideAPrefab")
            // {
            //     Debug.Log($"nor: {norId}");
            // }
            (bool found, GameObjectConfig config) = FindConfig(sceneGuid, norId);
            // string upkId = Utils.GlobalObjectIdNormStringNoPrefabLink(goId);
            // (bool found, SaintsHierarchyConfig.GameObjectConfig config) = FindConfig(sceneGuid, upkId);
            if (found)
            {
                return (true, config);
            }

            // IReadOnlyList<GameObject> prefabRootTopToBottom = GetPrefabRootTopToBottom(go);
            foreach ((GameObject prefabInstanceRoot, string relativePath) in GetPrefabRootTopToBottom(go))
            {
                // if (go.name == "PrefabInsideAPrefab")
                // {
                //     Debug.Log($"go={go.name}: {prefabInstanceRoot.name}->{relativePath}");
                // }
                // GameObject prefabAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(prefabInstanceRoot);
                string prefabPath =
                    AssetDatabase.GetAssetPath(
                        PrefabUtility.GetCorrespondingObjectFromOriginalSource(prefabInstanceRoot));
                // Debug.Log(prefabPath);
                if (string.IsNullOrEmpty(prefabPath))  // broken prefab
                {
                    return default;
                }
                // Debug.Log(prefabPath);
                GameObject prefabAsset;
                if(prefabPath.EndsWith(".prefab"))
                {
                    prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (prefabAsset == null)  // this prefab is not loaded by Unity yet.
                    {
                        continue;
                    }
                }
                else  // fbx etc
                {
                    // Debug.Log(AssetDatabase.LoadAssetAtPath<DefaultAsset>(prefabPath));
                    // Debug.Log(go);
                    // Debug.Log(prefabPath);
                    continue;
                    // foreach (Object o in AssetDatabase
                    //              .LoadAllAssetsAtPath(prefabPath))
                    // {
                    //     Debug.Log($"out: {o}");
                    // }
                    // prefabAsset = AssetDatabase
                    //     .LoadAllAssetsAtPath(prefabPath)
                    //     .OfType<GameObject>()
                    //     .FirstOrDefault();
                    // if (prefabAsset == null)
                    // {
                    //     Debug.LogWarning($"Failed to load file {prefabPath}. Please report this issue");
                    //     // return (false, default);
                    //     continue;
                    // }
                }

                // Debug.Log($"{prefabAsset}: {prefabPath}->{relativePath}");

                GameObject prefabSubGo;
                // ReSharper disable once ConvertIfStatementToConditionalTernaryExpression
                if (relativePath == "")
                {
                    prefabSubGo = prefabAsset;
                }
                else
                {
                    Transform subTarget = prefabAsset.transform.Find(relativePath);
                    if (subTarget == null)
                    {

#if SAINTSHIERARCHY_DEBUG
                        Debug.LogWarning($"Could not find prefab asset {prefabPath} relative to {relativePath}");
#endif
                        continue;
                    }
                    prefabSubGo = subTarget.gameObject;
                }
                GlobalObjectId prefabSubGoId = GlobalObjectId.GetGlobalObjectIdSlow(prefabSubGo);
                string prefabSubGoIdStr = GlobalObjectIdNormString(prefabSubGoId);
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefabAsset));
                // if (go.name == "PrefabInsideAPrefab")
                // {
                //     Debug.Log($"prefab prefabSubGo = {prefabSubGo.name}");
                //     Debug.Log($"prefab path = {prefabPath}");
                //     Debug.Log($"prefab={guid}/goId={prefabSubGoIdStr}");
                // }
                (bool found, GameObjectConfig config) prefabConfig = FindConfig(guid, prefabSubGoIdStr);
                if (prefabConfig.found)
                {
                    return (true, prefabConfig.config);
                }
            }

            return (false, default);
        }

        private static (bool found, GameObjectConfig config) FindConfig(string sceneGuid, string goIdString)
        {
            bool personalDisabled = !PersonalHierarchyConfig.instance.personalEnabled;
            List<SceneGuidToGoConfigs> sceneGuidToGoConfigsList = personalDisabled
                ? SaintsHierarchyConfig.instance.sceneGuidToGoConfigsList
                : PersonalHierarchyConfig.instance.sceneGuidToGoConfigsList;

            foreach (SceneGuidToGoConfigs sceneGuidToGoConfigs in sceneGuidToGoConfigsList)
            {
                if (sceneGuidToGoConfigs.sceneGuid == sceneGuid)
                {
                    foreach (GameObjectConfig gameObjectConfig in sceneGuidToGoConfigs.configs)
                    {
                        if (gameObjectConfig.globalObjectIdString == goIdString)
                        {
                            return (true, gameObjectConfig);
                        }
                    }
                }
            }

            return (false, default);
        }

        private static IReadOnlyList<(GameObject root, string path)> GetPrefabRootTopToBottom(GameObject go)
        {
            List<(GameObject, string)> result = new List<(GameObject, string)>();

            List<string> names = new List<string>();

            Transform current = go.transform;
            while (current != null)
            {
                if (PrefabUtility.IsAnyPrefabInstanceRoot(current.gameObject))
                {
                    string subName = string.Join("/", names);
                    result.Add((current.gameObject, subName));
                }
                names.Insert(0, current.name);
                current = current.parent;
            }

            result.Reverse();

            return result;
        }

        public readonly struct PrefabIconInfo
        {
            public readonly bool IsInstanceRoot;
            public readonly bool IsMissingPrefab;
            public readonly bool IsModelPrefab;
            public readonly Texture2D Icon;

            public PrefabIconInfo(bool isInstanceRoot, bool isMissingPrefab, bool isModelPrefab, Texture2D icon)
            {
                IsInstanceRoot = isInstanceRoot;
                IsMissingPrefab = isMissingPrefab;
                IsModelPrefab = isModelPrefab;
                Icon = icon;
            }
        }

        // Fix FBX nested inside a regular prefab reported as Regular.
        public static PrefabAssetType GetNearestPrefabAssetType(GameObject instanceRoot)
        {
            string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot);
            if (string.IsNullOrEmpty(assetPath))
            {
                return PrefabUtility.GetPrefabAssetType(instanceRoot);
            }

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            return PrefabUtility.GetPrefabAssetType(asset != null
                ? asset
                : instanceRoot);
        }

        public static PrefabIconInfo GetPrefabIconInfo(GameObject go)
        {
            if (go == null || !PrefabUtility.IsAnyPrefabInstanceRoot(go))
            {
                return default;
            }

            PrefabAssetType assetType = GetNearestPrefabAssetType(go);
            bool isMissingPrefab = PrefabUtility.GetPrefabInstanceStatus(go) == PrefabInstanceStatus.MissingAsset;
            string iconName;
            if (isMissingPrefab)
            {
                iconName = "d_console.warnicon";
            }
            else
            {
                iconName = assetType switch
                {
                    PrefabAssetType.Regular => "d_Prefab Icon",
                    PrefabAssetType.Variant => "d_PrefabVariant Icon",
                    PrefabAssetType.Model => "d_PrefabModel Icon",
                    _ => null,
                };
            }

            Texture2D icon = iconName == null
                ? null
                : (Texture2D)EditorGUIUtility.IconContent(iconName).image;

            return new PrefabIconInfo(true, isMissingPrefab, assetType == PrefabAssetType.Model, icon);
        }

        // Name decorations use legacy order: keep other components stable, with transforms last.
        public static List<(Component component, Texture2D icon)> GetSortedComponentIcons(
            Component[] allComponents, bool componentIconsForGeneralScripts, bool componentIconsForTransform)
        {
            return GetComponentIcons(allComponents, componentIconsForGeneralScripts, componentIconsForTransform)
                .OrderBy(each => each.component is Transform)  // always last
                .ToList();
        }

        // Keep legacy filtering, but emit icons in GetComponents order.
        public static List<(Component component, Texture2D icon)> GetComponentIcons(
            Component[] allComponents, bool componentIconsForGeneralScripts, bool componentIconsForTransform)
        {
            List<(Component component, Texture2D icon)> componentAndIcon = new List<(Component, Texture2D)>(allComponents.Length);
            bool hasCanvas = false;
            // Canvas may follow RectTransform, so determine its filtering effect first.
            foreach (Component component in allComponents)
            {
                if (component is Canvas)
                {
                    hasCanvas = true;
                    break;
                }
            }
            foreach (Component component in allComponents)
            {
                switch (component)
                {

#if SAINTSHIERARCHY_UNITY_RENDER_PIPELINES_CORE
                    case UnityEngine.Rendering.Volume:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetCachedIcon("d_Volume Icon.asset")));
                        }
                    }
                        break;
#endif
#if SAINTSHIERARCHY_WWISE
                    case AkInitializer:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetWwiseBrowserIcon()));
                        }
                    }
                        break;
                    case AkAudioListener:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetCachedIcon("wwise-audio-listener.psd")));
                        }
                    }
                        break;
                    case AkGameObj:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetCachedIcon("wwise-game-object.psd")));
                        }
                    }
                        break;
#endif

                    case Camera:
                    case Light:
                    case UnityEngine.EventSystems.EventSystem:
                    case CanvasRenderer:
                        if (componentIconsForGeneralScripts)
                        {
                            goto default;
                        }
                        break;
                    case RectTransform rt:
                        if (componentIconsForTransform && (!hasCanvas || componentIconsForGeneralScripts))
                        {
                            componentAndIcon.Add((rt,
                                EditorGUIUtility.IconContent("d_RectTransform Icon").image as Texture2D));
                        }
                        break;
                    case Transform trans:
                        if (componentIconsForTransform && componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((trans,
                                EditorGUIUtility.IconContent("Transform Icon").image as Texture2D));
                        }
                        break;
                    case Canvas:
                        if (componentIconsForGeneralScripts)
                        {
                            goto default;
                        }
                        break;
                    case ParticleSystemRenderer:  // Ignored
                        break;
#if SAINTSHIERARCHY_SPINE_UNITY
                    case Spine.Unity.SkeletonAnimation:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetCachedIcon("spine-icon.png")));
                        }
                    }
                        break;
                    case Spine.Unity.SkeletonGraphic:
                    {
                        if (componentIconsForGeneralScripts)
                        {
                            componentAndIcon.Add((component, GetCachedIcon("spine-skeleton-graphic.psd")));
                        }
                    }
                        break;
#endif
                    default:
                    {
                        if (component == null)
                        {
                            break;
                        }

                        Texture2D icon = EditorGUIUtility.GetIconForObject(component);
                        if (icon == null)
                        {
                            using(new DisableUnityLogScoop())
                            {
                                icon =
                                    EditorGUIUtility.IconContent($"d_{component.GetType().Name} Icon")
                                        ?.image as Texture2D;
                            }


                            if(icon == null)
                            {
                                using(new DisableUnityLogScoop())
                                {
                                    icon =
                                        EditorGUIUtility.IconContent($"{component.GetType().Name} Icon")
                                            ?.image as Texture2D;
                                }
                            }
                        }

                        MonoBehaviour monoBehaviour = component as MonoBehaviour;
                        bool isMonoBehaviour = monoBehaviour != null;
                        if (!componentIconsForGeneralScripts && isMonoBehaviour && IsGeneralScriptIcon(icon))
                        {
                            icon = null;
                        }

                        if (icon == null && isMonoBehaviour)
                        {
                            MonoScript script = MonoScript.FromMonoBehaviour(monoBehaviour);
                            if(script != null)
                            {
                                Texture2D scriptIcon = AssetPreview.GetMiniThumbnail(script);
                                if(scriptIcon != null)
                                {
                                    bool isGeneralScriptIcon = IsGeneralScriptIcon(scriptIcon);
                                    if (!isGeneralScriptIcon || componentIconsForGeneralScripts)
                                    {
                                        icon = scriptIcon;
                                    }
                                }
                            }
                        }

                        if (icon == null && componentIconsForGeneralScripts)
                        {
                            icon = GetCachedIcon("question-mark-grey-20.png");
                        }
                        if (icon != null)
                        {
                            componentAndIcon.Add((component, icon));
                        }
                    }
                        break;
                }
            }

            return componentAndIcon;
        }

        private static bool IsGeneralScriptIcon(Texture2D icon)
        {
            return icon != null && (icon.name == "d_cs Script Icon" || icon.name == "cs Script Icon");
        }

        public static Texture2D GetIconByComponent(IEnumerable<Component> components)
        {
            foreach (Component comp in components)
            {
                switch (comp)
                {
                    case IHierarchyIconPath hierarchyIconPath:
                        return GetCachedIcon(hierarchyIconPath.HierarchyIconPath);
                    case IHierarchyIconTexture2D hierarchyIconTexture2D:
                        return hierarchyIconTexture2D.HierarchyIconTexture2D;
#if SAINTSHIERARCHY_USE_LEGACY
                    case Camera:
                        return (Texture2D)EditorGUIUtility.IconContent("d_Camera Icon").image;
                    case Light:
                        return (Texture2D)EditorGUIUtility.IconContent("d_DirectionalLight Icon").image;
                    case Canvas:
                        return (Texture2D)EditorGUIUtility.IconContent("d_Canvas Icon").image;
                    case UnityEngine.EventSystems.EventSystem:
                        return (Texture2D)EditorGUIUtility.IconContent("d_EventSystem Icon").image;

#if SAINTSHIERARCHY_UNITY_RENDER_PIPELINES_CORE
                    case UnityEngine.Rendering.Volume:
                        return GetCachedIcon("d_Volume Icon.asset");
#endif

#endif
#if SAINTSHIERARCHY_SPINE_UNITY
                    case Spine.Unity.SkeletonAnimation:
                        return GetCachedIcon("spine-icon.png");
                    case Spine.Unity.SkeletonGraphic:
                        return GetCachedIcon("spine-skeleton-graphic.psd");
#endif
#if SAINTSHIERARCHY_WWISE
                    case AkInitializer:
                        return GetWwiseBrowserIcon();
#endif
                }
            }

            return null;
        }

        private static readonly Dictionary<string, Texture2D> NameToTexture2DCache = new Dictionary<string, Texture2D>();

        private static Texture2D GetWwiseBrowserIcon()
        {
            const string cacheKey = "WwiseBrowserIcon";
            if (NameToTexture2DCache.TryGetValue(cacheKey, out Texture2D cached))
            {
                return cached;
            }

            foreach (string path in ContextMenuDefaults.DefaultIcons["Hierarchy/Wwise"])
            {
                Texture2D icon = HierarchyContextUtil.LoadIcon(path);
                if (icon != null)
                {
                    return NameToTexture2DCache[cacheKey] = icon;
                }
            }

            return NameToTexture2DCache[cacheKey] = null;
        }

        public static Texture2D GetCachedIcon(string name)
        {
            if (NameToTexture2DCache.TryGetValue(name, out Texture2D cache))
            {
                return cache;
            }

            return NameToTexture2DCache[name] = LoadResource<Texture2D>(name);
        }

        public static Texture2D LoadAndCache(string resourcePath) => GetCachedIcon(resourcePath);

        public static (bool hasUnderline, Color underlineColor) GetUnderline(string iconName)
        {
            return iconName switch
            {
                "sv_label_0" => (true, new Color32(140, 140, 140, 255)),
                "sv_label_1" => (true, new Color32(70, 119, 202, 255)),
                "sv_label_2" => (true, new Color32(65, 184, 161, 255)),
                "sv_label_3" => (true, new Color32(48, 188, 47, 255)),
                "sv_label_4" => (true, new Color32(234, 206, 43, 255)),
                "sv_label_5" => (true, new Color32(229, 135, 35, 255)),
                "sv_label_6" => (true, new Color32(204, 39, 39, 255)),
                "sv_label_7" => (true, new Color32(187, 72, 170, 255)),
                _ => ((bool hasUnderline, Color underlineColor))(false, default)
            };
        }

        /// <see href="https://uninomicon.com/globalobjectid">Prefabs have two GlobalObjectIds</see>
        public static (bool converted, GlobalObjectId result) ConvertPrefabGidToUnpackedGid(GlobalObjectId id)
        {
            ulong fileId = (id.targetObjectId ^ id.targetPrefabId) & 0x7fffffffffffffff;
            bool success = GlobalObjectId.TryParse(
                $"GlobalObjectId_V1-{id.identifierType}-{id.assetGUID}-{fileId}-0",
                out GlobalObjectId unpackedGid);
            // Assert.IsTrue(success);
            // return unpackedGid;
            return (success, unpackedGid);
        }
    }
}
