using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OptiBep
{
    internal sealed class ReflectedStateStore
    {
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<EntryKey, Entry> index = new Dictionary<EntryKey, Entry>();
        private int nextPruneCount = 16;

        public bool Override(UnityEngine.Object target, string memberName, object value)
        {
            if (entries.Count >= nextPruneCount)
                PruneDestroyed();

            if (target == null || string.IsNullOrEmpty(memberName))
                return false;

            MemberInfo member = ResolveMember(target.GetType(), memberName);
            if (member == null)
                return false;

            EntryKey key = new EntryKey(target, member);
            if (!index.ContainsKey(key))
            {
                object original;
                try { original = GetValue(target, member); }
                catch { return false; }

                Entry entry = new Entry(target, member, original);
                entries.Add(entry);
                index.Add(key, entry);
            }

            return Set(target, member, value);
        }

        public void Restore(UnityEngine.Object target, string memberName)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry entry = entries[i];
                if (entry.Target != target || entry.Member.Name != memberName)
                    continue;

                entry.Restore();
                entries.RemoveAt(i);
                if (entry.Target != null)
                    index.Remove(new EntryKey(entry.Target, entry.Member));
            }
        }

        public void RestoreAll()
        {
            for (int i = entries.Count - 1; i >= 0; i--)
                entries[i].Restore();

            entries.Clear();
            index.Clear();
        }


        private void PruneDestroyed()
        {
            int before = entries.Count;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].Target == null)
                    entries.RemoveAt(i);
            }

            // Rebuild instead of removing dead keys: hashing a destroyed Unity object is not
            // guaranteed to be safe on every backend.
            if (entries.Count != before)
            {
                index.Clear();
                for (int i = 0; i < entries.Count; i++)
                    index[new EntryKey(entries[i].Target, entries[i].Member)] = entries[i];
            }

            nextPruneCount = Math.Max(16, entries.Count * 2);
        }

        private static readonly Dictionary<KeyValuePair<Type, string>, MemberInfo> MemberCache =
            new Dictionary<KeyValuePair<Type, string>, MemberInfo>();

        private static MemberInfo ResolveMember(Type type, string memberName)
        {
            KeyValuePair<Type, string> key = new KeyValuePair<Type, string>(type, memberName);
            MemberInfo member;
            if (MemberCache.TryGetValue(key, out member))
                return member;

            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            PropertyInfo property = null;
            try { property = type.GetProperty(memberName, flags); }
            catch { }

            if (property != null && property.CanRead && property.CanWrite)
            {
                member = property;
            }
            else
            {
                try { member = type.GetField(memberName, flags); }
                catch { member = null; }
            }

            MemberCache[key] = member;
            return member;
        }

        private static object GetValue(UnityEngine.Object target, MemberInfo member)
        {
            PropertyInfo property = member as PropertyInfo;
            if (property != null)
                return property.GetValue(target, null);
            return ((FieldInfo)member).GetValue(target);
        }

        private static bool Set(UnityEngine.Object target, MemberInfo member, object value)
        {
            try
            {
                PropertyInfo property = member as PropertyInfo;
                if (property != null)
                {
                    property.SetValue(target, ReflectionUtil.ConvertValue(value, property.PropertyType), null);
                    return true;
                }

                FieldInfo field = member as FieldInfo;
                if (field != null)
                {
                    field.SetValue(target, ReflectionUtil.ConvertValue(value, field.FieldType));
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        private struct EntryKey : IEquatable<EntryKey>
        {
            private readonly UnityEngine.Object target;
            private readonly MemberInfo member;

            public EntryKey(UnityEngine.Object target, MemberInfo member)
            {
                this.target = target;
                this.member = member;
            }

            public bool Equals(EntryKey other)
            {
                return member == other.member && object.Equals(target, other.target);
            }

            public override bool Equals(object obj)
            {
                return obj is EntryKey && Equals((EntryKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return target.GetHashCode() * 397 ^ member.GetHashCode();
                }
            }
        }

        private sealed class Entry
        {
            public readonly UnityEngine.Object Target;
            public readonly MemberInfo Member;
            public readonly object Original;

            public Entry(UnityEngine.Object target, MemberInfo member, object original)
            {
                Target = target;
                Member = member;
                Original = original;
            }

            public void Restore()
            {
                if (Target == null || Member == null)
                    return;

                Set(Target, Member, Original);
            }
        }
    }
}
