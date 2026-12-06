using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace Basketball.Unity.Tests
{
    // 테스트 전용: 객체 그래프를 통째로 복사한다 (시즌을 한 번만 굴리고 테스트마다 복사본을 쓰기 위해).
    // 필드를 그대로 옮기므로 Dictionary·HashSet의 내부 순서도 같다. 주소 해시에 기대는 해시 컬렉션, 진행 중인 작업(Task)·유니티 객체를 만나면 멈춘다
    internal static class TestDeepClone
    {
        public static T Of<T>(T source) => (T)new Cloner().Copy(source);

        // 게임 어셈블리(Basketball.*)의 static readonly 필드가 가리키는 객체
        private static HashSet<object> _staticRoots;

        private static HashSet<object> StaticRoots
        {
            get
            {
                if (_staticRoots != null) return _staticRoots;
                var roots = new HashSet<object>(RefEq.Instance);
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string name = asm.GetName().Name;
                    if (name != "Basketball.Sim" && name != "Basketball.Unity") continue;
                    Type[] types;
                    try { types = asm.GetTypes(); }
                    catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, x => x != null); }
                    foreach (Type type in types)
                    {
                        if (type.ContainsGenericParameters) continue;
                        foreach (FieldInfo f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            if (!f.IsInitOnly || f.FieldType.IsValueType) continue;
                            object v = f.GetValue(null);
                            if (v != null && !(v is UnityEngine.Object)) roots.Add(v);
                        }
                    }
                }
                _staticRoots = roots;
                return roots;
            }
        }

        private sealed class Cloner
        {
            private readonly Dictionary<object, object> _done = new Dictionary<object, object>(RefEq.Instance);

            public object Copy(object o)
            {
                if (o == null) return null;
                Type t = o.GetType();
                TypeInfo info = TypeInfo.Of(t);
                if (info.Shared) return o;
                if (!t.IsValueType && _done.TryGetValue(o, out object seen)) return seen;
                if (!t.IsValueType && StaticRoots.Contains(o)) return o;   // 게임 코드의 static readonly 값은 원본도 같이 쓴다 (참조 비교가 그대로 맞게)
                if (o is Delegate d) return CopyDelegate(d);
                if (t.IsArray) return CopyArray((Array)o, t);
                if (info.Forbidden != null) throw new NotSupportedException($"TestDeepClone cannot copy {t.FullName}: {info.Forbidden}");
                if (info.HashKeyed) CheckStableKeys(o, t, info);

                object clone = FormatterServices.GetUninitializedObject(t);
                if (!t.IsValueType) _done[o] = clone;
                foreach (FieldInfo f in info.Fields) f.SetValue(clone, Copy(f.GetValue(o)));
                return clone;
            }

            private object CopyArray(Array a, Type t)
            {
                Type element = t.GetElementType();
                if (TypeInfo.SharedByDeclaration(element))
                {
                    object shallow = a.Clone();
                    _done[a] = shallow;
                    return shallow;
                }
                int[] lengths = new int[a.Rank];
                int[] lower = new int[a.Rank];
                for (int r = 0; r < a.Rank; r++)
                {
                    lengths[r] = a.GetLength(r);
                    lower[r] = a.GetLowerBound(r);
                }
                Array clone = Array.CreateInstance(element, lengths, lower);
                _done[a] = clone;
                if (a.Length == 0) return clone;
                if (a.Rank == 1)
                {
                    for (int i = lower[0]; i < lower[0] + lengths[0]; i++) clone.SetValue(Copy(a.GetValue(i)), i);
                    return clone;
                }
                int[] index = (int[])lower.Clone();
                for (long n = 0; n < a.LongLength; n++)
                {
                    clone.SetValue(Copy(a.GetValue(index)), index);
                    for (int r = a.Rank - 1; r >= 0; r--)
                    {
                        if (++index[r] < lower[r] + lengths[r]) break;
                        index[r] = lower[r];
                    }
                }
                return clone;
            }

            private object CopyDelegate(Delegate d)
            {
                Delegate result = null;
                foreach (Delegate one in d.GetInvocationList())
                {
                    object target = Copy(one.Target);
                    Delegate copy = target == null
                        ? Delegate.CreateDelegate(one.GetType(), one.Method)
                        : Delegate.CreateDelegate(one.GetType(), target, one.Method);
                    result = Delegate.Combine(result, copy);
                }
                _done[d] = result;
                return result;
            }

            // 필드를 그대로 옮긴 해시 컬렉션은 키 해시가 객체 주소에 기대지 않아야 같은 칸을 찾는다
            private static void CheckStableKeys(object collection, Type t, TypeInfo info)
            {
                foreach (object entry in (System.Collections.IEnumerable)collection)
                {
                    object key = entry;
                    Type et = entry?.GetType();
                    if (et != null && et.IsGenericType && et.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                        key = et.GetProperty("Key").GetValue(entry);
                    if (key != null && !TypeInfo.HasStableHash(key.GetType()))
                        throw new NotSupportedException($"TestDeepClone: {t.FullName} has key {key.GetType().FullName} hashed by identity");
                }
                object comparer = info.Comparer?.GetValue(collection);
                if (comparer != null && !TypeInfo.IsSystemComparer(comparer.GetType()))
                    throw new NotSupportedException($"TestDeepClone: {t.FullName} uses comparer {comparer.GetType().FullName}");
            }
        }

        private sealed class TypeInfo
        {
            private static readonly Dictionary<Type, TypeInfo> Cache = new Dictionary<Type, TypeInfo>();

            public bool Shared;          // 그대로 같이 써도 되는 값 (불변 값, 상태 없는 객체)
            public FieldInfo[] Fields = Array.Empty<FieldInfo>();
            public string Forbidden;
            public bool HashKeyed;
            public FieldInfo Comparer;

            public static TypeInfo Of(Type t)
            {
                lock (Cache)
                {
                    if (Cache.TryGetValue(t, out TypeInfo info)) return info;
                    info = new TypeInfo();
                    Cache[t] = info;   // 자기 자신을 필드로 가진 구조를 위해 먼저 넣는다
                    Fill(info, t);
                    return info;
                }
            }

            private static void Fill(TypeInfo info, Type t)
            {
                if (t.IsPrimitive || t.IsEnum || t.IsPointer || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime)
                    || t == typeof(TimeSpan) || t == typeof(Guid) || t == typeof(IntPtr) || t == typeof(UIntPtr)
                    || typeof(Type).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t))
                {
                    info.Shared = true;
                    return;
                }
                if (t.IsArray || typeof(Delegate).IsAssignableFrom(t)) return;
                if (typeof(UnityEngine.Object).IsAssignableFrom(t)) info.Forbidden = "unity object";
                else if (typeof(System.Threading.Tasks.Task).IsAssignableFrom(t)) info.Forbidden = "running task";
                else if (typeof(System.Threading.Thread).IsAssignableFrom(t)) info.Forbidden = "thread";
                else if (typeof(System.Threading.WaitHandle).IsAssignableFrom(t)) info.Forbidden = "wait handle";
                else if (typeof(System.IO.Stream).IsAssignableFrom(t)) info.Forbidden = "stream";
                else if (typeof(System.Collections.Hashtable).IsAssignableFrom(t)) info.Forbidden = "hashtable";
                else if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(ConditionalWeakTable<,>)) info.Forbidden = "weak table";

                var fields = new List<FieldInfo>();
                for (Type c = t; c != null && c != typeof(object) && c != typeof(ValueType); c = c.BaseType)
                {
                    foreach (FieldInfo f in c.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        fields.Add(f);
                }
                info.Fields = fields.ToArray();
                if (info.Forbidden != null) return;
                // 상태가 없는 객체(정적 람다 모음, 기본 비교자)는 같이 쓴다. 값 타입은 안에 참조가 없을 때만
                if (!t.IsValueType && fields.Count == 0) info.Shared = true;
                if (t.IsValueType && fields.TrueForAll(f => SharedByDeclaration(f.FieldType))) info.Shared = true;

                if (!t.IsGenericType) return;
                Type def = t.GetGenericTypeDefinition();
                if (def == typeof(Dictionary<,>) || def == typeof(HashSet<>))
                {
                    info.HashKeyed = true;
                    info.Comparer = fields.Find(f => f.Name.IndexOf("comparer", StringComparison.OrdinalIgnoreCase) >= 0);
                }
                else if (def.FullName != null && def.FullName.StartsWith("System.Linq.Lookup", StringComparison.Ordinal))
                {
                    info.Forbidden = "lookup";
                }
            }

            // 선언 타입만 보고도 같이 써도 되는지 (object·인터페이스·상속 가능한 클래스 자리는 실제 값이 무엇일지 모른다)
            public static bool SharedByDeclaration(Type t) => (t.IsValueType || t.IsSealed) && !t.IsArray && Of(t).Shared;

            public static bool HasStableHash(Type t)
            {
                if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime) || t == typeof(Guid)) return true;
                MethodInfo hash = t.GetMethod("GetHashCode", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (hash == null || hash.DeclaringType == typeof(object)) return false;
                if (hash.DeclaringType == typeof(ValueType) || (t.IsGenericType && t.FullName != null && t.FullName.StartsWith("System.ValueTuple", StringComparison.Ordinal)))
                {
                    // 기본 구조체 해시·튜플 해시: 안의 필드가 모두 안정적일 때만
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (!HasStableHash(f.FieldType)) return false;
                    }
                }
                return true;
            }

            // 기본 비교자·StringComparer처럼 내용으로만 비교하는 System 비교자
            public static bool IsSystemComparer(Type t) =>
                t.Namespace != null && t.Namespace.StartsWith("System", StringComparison.Ordinal);
        }

        private sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq Instance = new RefEq();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
