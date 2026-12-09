using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    internal static class ReflectionUtil
    {
        private static readonly Dictionary<string, Type> TypeCache = new Dictionary<string, Type>();
        private static readonly object TypeCacheLock = new object();
        private static readonly HashSet<string> MissingTypes = new HashSet<string>();
        private static int assemblyGeneration;
        private static readonly Dictionary<MemberKey, MemberPair> MemberCache = new Dictionary<MemberKey, MemberPair>();
        private static readonly object MemberCacheLock = new object();
        private static MethodInfo findObjectsMethod;
        private static bool findObjectsResolved;

        static ReflectionUtil()
        {
            // A miss is only final until another assembly loads.
            try
            {
                AppDomain.CurrentDomain.AssemblyLoad += delegate
                {
                    lock (TypeCacheLock)
                    {
                        assemblyGeneration++;
                        MissingTypes.Clear();
                    }
                };
            }
            catch
            {
            }
        }

        public static Type FindType(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
                return null;

            int generation;
            lock (TypeCacheLock)
            {
                generation = assemblyGeneration;
                Type cached;
                if (TypeCache.TryGetValue(fullName, out cached))
                    return cached;
                if (MissingTypes.Contains(fullName))
                    return null;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null)
                    {
                        lock (TypeCacheLock)
                            TypeCache[fullName] = type;
                        return type;
                    }
                }
                catch
                {
                }
            }

            lock (TypeCacheLock)
            {
                if (generation == assemblyGeneration)
                    MissingTypes.Add(fullName);
            }
            return null;
        }

        public static UnityEngine.Object[] FindObjects(Type type)
        {
            if (type == null)
                return new UnityEngine.Object[0];

            try
            {
                if (!findObjectsResolved)
                {
                    findObjectsResolved = true;
                    findObjectsMethod = typeof(UnityEngine.Object).GetMethod(
                        "FindObjectsOfType",
                        BindingFlags.Static | BindingFlags.Public,
                        null,
                        new Type[] { typeof(Type) },
                        null);
                }

                MethodInfo method = findObjectsMethod;
                if (method != null)
                {
                    object result = method.Invoke(null, new object[] { type });
                    UnityEngine.Object[] objects = result as UnityEngine.Object[];
                    if (objects != null)
                        return objects;
                }
            }
            catch
            {
            }

            return new UnityEngine.Object[0];
        }

        public static object GetMember(object target, string name)
        {
            if (target == null)
                return null;

            Type type = target.GetType();
            MemberPair members = ResolveMembers(type, name, false);

            try
            {
                PropertyInfo property = members.Property;
                if (property != null && property.CanRead)
                    return property.GetValue(target, null);
            }
            catch
            {
            }

            try
            {
                FieldInfo field = members.Field;
                if (field != null)
                    return field.GetValue(target);
            }
            catch
            {
            }

            return null;
        }

        public static bool SetMember(object target, string name, object value)
        {
            if (target == null)
                return false;

            Type type = target.GetType();
            MemberPair members = ResolveMembers(type, name, false);

            try
            {
                PropertyInfo property = members.Property;
                if (property != null && property.CanWrite)
                {
                    object converted = ConvertValue(value, property.PropertyType);
                    property.SetValue(target, converted, null);
                    return true;
                }
            }
            catch
            {
            }

            try
            {
                FieldInfo field = members.Field;
                if (field != null)
                {
                    object converted = ConvertValue(value, field.FieldType);
                    field.SetValue(target, converted);
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        public static object GetStaticMember(Type type, string name)
        {
            if (type == null)
                return null;

            MemberPair members = ResolveMembers(type, name, true);

            try
            {
                PropertyInfo property = members.Property;
                if (property != null && property.CanRead)
                    return property.GetValue(null, null);
            }
            catch
            {
            }

            try
            {
                FieldInfo field = members.Field;
                if (field != null)
                    return field.GetValue(null);
            }
            catch
            {
            }

            return null;
        }

        public static bool SetStaticMember(Type type, string name, object value)
        {
            if (type == null)
                return false;

            MemberPair members = ResolveMembers(type, name, true);

            try
            {
                PropertyInfo property = members.Property;
                if (property != null && property.CanWrite)
                {
                    property.SetValue(null, ConvertValue(value, property.PropertyType), null);
                    return true;
                }
            }
            catch
            {
            }

            try
            {
                FieldInfo field = members.Field;
                if (field != null)
                {
                    field.SetValue(null, ConvertValue(value, field.FieldType));
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        public static object ConvertValue(object value, Type targetType)
        {
            if (targetType == null)
                return value;

            if (value == null)
                return null;

            Type valueType = value.GetType();
            if (targetType.IsAssignableFrom(valueType))
                return value;

            if (targetType.IsEnum)
            {
                try
                {
                    return Enum.ToObject(targetType, Convert.ToInt32(value));
                }
                catch
                {
                    return value;
                }
            }

            try
            {
                return Convert.ChangeType(value, targetType);
            }
            catch
            {
                return value;
            }
        }

        public static bool NameContains(UnityEngine.Object obj, string token)
        {
            if (obj == null || string.IsNullOrEmpty(token))
                return false;

            string name = obj.name;
            return !string.IsNullOrEmpty(name) &&
                   name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static MemberPair ResolveMembers(Type type, string name, bool isStatic)
        {
            if (type == null || string.IsNullOrEmpty(name))
                return MemberPair.Empty;

            MemberKey key = new MemberKey(type, name, isStatic);
            MemberPair members;
            lock (MemberCacheLock)
            {
                if (MemberCache.TryGetValue(key, out members))
                    return members;
            }

            BindingFlags flags = (isStatic ? BindingFlags.Static : BindingFlags.Instance) |
                                 BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo property = null;
            FieldInfo field = null;
            try { property = type.GetProperty(name, flags); }
            catch { }
            try { field = type.GetField(name, flags); }
            catch { }

            members = new MemberPair(property, field);
            lock (MemberCacheLock)
                MemberCache[key] = members;
            return members;
        }

        private struct MemberKey : IEquatable<MemberKey>
        {
            private readonly Type type;
            private readonly string name;
            private readonly bool isStatic;

            public MemberKey(Type type, string name, bool isStatic)
            {
                this.type = type;
                this.name = name;
                this.isStatic = isStatic;
            }

            public bool Equals(MemberKey other)
            {
                return type == other.type && isStatic == other.isStatic &&
                       string.Equals(name, other.name, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is MemberKey && Equals((MemberKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = type.GetHashCode() * 397 ^ name.GetHashCode();
                    return isStatic ? ~hash : hash;
                }
            }
        }

        private sealed class MemberPair
        {
            public static readonly MemberPair Empty = new MemberPair(null, null);

            public readonly PropertyInfo Property;
            public readonly FieldInfo Field;

            public MemberPair(PropertyInfo property, FieldInfo field)
            {
                Property = property;
                Field = field;
            }
        }
    }
}
