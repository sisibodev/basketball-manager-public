using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Basketball.Unity.Data
{
    // 세이브 모델 ↔ MessagePack. 객체는 {속성 이름: 값} 맵, 열거형은 이름 문자열 (JSON 세이브와 같은 규칙이라 항목이 늘거나 줄어도 읽힌다).
    // 다루는 것: 공개 속성(쓸 수 있거나 생성자 인자로 받는 것), 배열·리스트·딕셔너리, null 가능한 값, 기본 값 형식.
    // 계산만 하는 읽기 전용 속성(쓸 곳이 없는 것)은 쓰지 않는다. 형식마다 구조를 한 번만 살펴 외워 둔다
    public static class MsgPackMapper
    {
        private enum Kind
        {
            Bool,
            Int,
            UInt64,
            Float,
            String,
            Enum,
            Nullable,
            Array,
            Collection,
            Dictionary,
            Object,
        }

        private sealed class Member
        {
            public string Name;
            public Type Type;
            public PropertyInfo Property;
            public bool Writable;
            public int CtorIndex = -1;
            public Func<object, object> Get;     // 미리 만들어 둔 읽기·쓰기 (리플렉션 호출보다 빠르다)
            public Action<object, object> Set;
        }

        private sealed class Plan
        {
            public Kind Kind;
            public Type Type;
            public Type Element;          // Nullable·배열·컬렉션의 요소, 딕셔너리의 값
            public Type Key;              // 딕셔너리의 키
            public Member[] Members;
            public Dictionary<string, Member> ByName;
            public ConstructorInfo Ctor;  // 기본 생성자가 없는 형식만
            public int CtorArgs;
            public Dictionary<string, object> EnumByName;
            public Dictionary<object, string> EnumNames;
            public Func<object> New;      // 기본 생성자
        }

        // (object o) => (object)((T)o).Prop. 만들 수 없으면(구조체 등) 리플렉션으로
        private static Func<object, object> Getter(PropertyInfo p)
        {
            try
            {
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                Expression body = Expression.Convert(Expression.Property(Expression.Convert(o, p.DeclaringType), p), typeof(object));
                return Expression.Lambda<Func<object, object>>(body, o).Compile();
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException)
            {
                return p.GetValue;
            }
        }

        private static Action<object, object> Setter(PropertyInfo p)
        {
            if (p.GetSetMethod() == null) return null;
            if (p.DeclaringType.IsValueType) return p.SetValue;   // 상자 속 구조체는 리플렉션으로만 바꿀 수 있다
            try
            {
                ParameterExpression o = Expression.Parameter(typeof(object), "o");
                ParameterExpression v = Expression.Parameter(typeof(object), "v");
                Expression body = Expression.Assign(Expression.Property(Expression.Convert(o, p.DeclaringType), p), Expression.Convert(v, p.PropertyType));
                return Expression.Lambda<Action<object, object>>(body, o, v).Compile();
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException)
            {
                return p.SetValue;
            }
        }

        private static Func<object> Creator(Type type)
        {
            try
            {
                return Expression.Lambda<Func<object>>(Expression.Convert(Expression.New(type), typeof(object))).Compile();
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is InvalidOperationException || ex is ArgumentException)
            {
                return () => Activator.CreateInstance(type);
            }
        }

        private static readonly Dictionary<Type, Plan> Plans = new Dictionary<Type, Plan>();
        private static readonly object Gate = new object();

        public static void Write<T>(MsgPackWriter w, T value) => WriteValue(w, typeof(T), value);

        public static T Read<T>(MsgPackReader r) => (T)ReadValue(r, typeof(T));

        private static Plan PlanOf(Type type)
        {
            lock (Gate)
            {
                if (Plans.TryGetValue(type, out Plan cached)) return cached;
                Plan plan = Build(type);
                Plans[type] = plan;
                return plan;
            }
        }

        private static Plan Build(Type type)
        {
            var plan = new Plan { Type = type };
            Type nullable = Nullable.GetUnderlyingType(type);
            if (nullable != null)
            {
                plan.Kind = Kind.Nullable;
                plan.Element = nullable;
                return plan;
            }
            if (type == typeof(bool)) plan.Kind = Kind.Bool;
            else if (type == typeof(string)) plan.Kind = Kind.String;
            else if (type == typeof(ulong)) plan.Kind = Kind.UInt64;
            else if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(sbyte) || type == typeof(byte) || type == typeof(ushort)
                     || type == typeof(uint) || type == typeof(char)) plan.Kind = Kind.Int;
            else if (type == typeof(double) || type == typeof(float)) plan.Kind = Kind.Float;
            else if (type.IsEnum) BuildEnum(plan);
            else if (type.IsArray)
            {
                plan.Kind = Kind.Array;
                plan.Element = type.GetElementType();
            }
            else if (DictionaryTypes(type, out Type key, out Type val))
            {
                plan.Kind = Kind.Dictionary;
                plan.Key = key;
                plan.Element = val;
            }
            else if (ElementType(type) is Type element)
            {
                plan.Kind = Kind.Collection;
                plan.Element = element;
            }
            else BuildObject(plan);
            return plan;
        }

        private static void BuildEnum(Plan plan)
        {
            plan.Kind = Kind.Enum;
            plan.EnumByName = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            plan.EnumNames = new Dictionary<object, string>();
            foreach (object v in Enum.GetValues(plan.Type))
            {
                string name = Enum.GetName(plan.Type, v);
                if (!plan.EnumNames.ContainsKey(v)) plan.EnumNames[v] = name;
                plan.EnumByName[name] = v;
            }
        }

        private static bool DictionaryTypes(Type type, out Type key, out Type value)
        {
            key = value = null;
            Type dict = type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(IDictionary<,>) || type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
                ? type
                : type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDictionary<,>));
            if (dict == null) return false;
            Type[] args = dict.GetGenericArguments();
            key = args[0];
            value = args[1];
            return true;
        }

        // List<T>·IReadOnlyList<T>·IEnumerable<T> 같은 것의 요소 형식 (문자열 제외)
        private static Type ElementType(Type type)
        {
            if (type == typeof(string)) return null;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)) return type.GetGenericArguments()[0];
            Type e = type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return e?.GetGenericArguments()[0];
        }

        private static void BuildObject(Plan plan)
        {
            Type type = plan.Type;
            plan.Kind = Kind.Object;
            PropertyInfo[] props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetIndexParameters().Length == 0 && p.GetGetMethod() != null).ToArray();
            ConstructorInfo empty = type.GetConstructor(Type.EmptyTypes);
            if (!type.IsValueType && empty == null)
            {
                // 기본 생성자가 없으면 인자 이름이 모두 속성 이름과 맞는 생성자 중 가장 긴 것 (JSON 읽기와 같은 방식)
                plan.Ctor = type.GetConstructors()
                    .Where(c => c.GetParameters().All(a => props.Any(p => string.Equals(p.Name, a.Name, StringComparison.OrdinalIgnoreCase))))
                    .OrderByDescending(c => c.GetParameters().Length).FirstOrDefault()
                    ?? throw new NotSupportedException($"{type.Name} has no constructor the save format can use");
                plan.CtorArgs = plan.Ctor.GetParameters().Length;
            }
            ParameterInfo[] args = plan.Ctor?.GetParameters() ?? Array.Empty<ParameterInfo>();
            var members = new List<Member>();
            foreach (PropertyInfo p in props)
            {
                int index = Array.FindIndex(args, a => string.Equals(a.Name, p.Name, StringComparison.OrdinalIgnoreCase));
                bool writable = p.GetSetMethod() != null;
                if (!writable && index < 0) continue;   // 계산만 하는 속성은 저장하지 않는다
                members.Add(new Member
                {
                    Name = p.Name, Type = p.PropertyType, Property = p, Writable = writable, CtorIndex = index,
                    Get = Getter(p), Set = writable ? Setter(p) : null,
                });
            }
            if (plan.Ctor == null) plan.New = Creator(type);
            plan.Members = members.ToArray();
            plan.ByName = new Dictionary<string, Member>(StringComparer.OrdinalIgnoreCase);
            foreach (Member m in plan.Members) plan.ByName[m.Name] = m;
        }

        // ── 쓰기 ──

        private static void WriteValue(MsgPackWriter w, Type type, object value)
        {
            Plan plan = PlanOf(type);
            if (value == null)
            {
                w.WriteNil();
                return;
            }
            switch (plan.Kind)
            {
                case Kind.Bool: w.WriteBool((bool)value); return;
                case Kind.String: w.WriteString((string)value); return;
                case Kind.UInt64: w.WriteUInt((ulong)value); return;
                case Kind.Int: w.WriteInt(Convert.ToInt64(value)); return;
                case Kind.Float: w.WriteDouble(Convert.ToDouble(value)); return;
                case Kind.Enum:
                    w.WriteString(plan.EnumNames.TryGetValue(value, out string name) ? name : value.ToString());
                    return;
                case Kind.Nullable: WriteValue(w, plan.Element, value); return;
                case Kind.Array:
                {
                    if (value is int[] ints)
                    {
                        // 세이브에서 가장 많은 것 (능력치·기록·보관 경기 이벤트): 상자에 넣지 않고 바로
                        w.WriteArrayHeader(ints.Length);
                        foreach (int n in ints) w.WriteInt(n);
                        return;
                    }
                    var array = (Array)value;
                    w.WriteArrayHeader(array.Length);
                    foreach (object item in array) WriteValue(w, plan.Element, item);
                    return;
                }
                case Kind.Collection:
                {
                    var items = ((IEnumerable)value).Cast<object>().ToList();
                    w.WriteArrayHeader(items.Count);
                    foreach (object item in items) WriteValue(w, plan.Element, item);
                    return;
                }
                case Kind.Dictionary:
                {
                    var entries = ((IEnumerable)value).Cast<object>().ToList();
                    w.WriteMapHeader(entries.Count);
                    foreach (object entry in entries)
                    {
                        Type kv = entry.GetType();
                        WriteValue(w, plan.Key, kv.GetProperty("Key").GetValue(entry));
                        WriteValue(w, plan.Element, kv.GetProperty("Value").GetValue(entry));
                    }
                    return;
                }
                default:
                    w.WriteMapHeader(plan.Members.Length);
                    foreach (Member m in plan.Members)
                    {
                        w.WriteString(m.Name);
                        WriteValue(w, m.Type, m.Get(value));
                    }
                    return;
            }
        }

        // ── 읽기 ──

        private static object ReadValue(MsgPackReader r, Type type)
        {
            Plan plan = PlanOf(type);
            if (r.TryReadNil()) return type.IsValueType && plan.Kind != Kind.Nullable ? Activator.CreateInstance(type) : null;
            switch (plan.Kind)
            {
                case Kind.Bool: return r.ReadBool();
                case Kind.String: return r.ReadString();
                case Kind.UInt64: return r.ReadUInt();
                case Kind.Int: return type == typeof(int) ? (object)checked((int)r.ReadInt()) : type == typeof(long) ? r.ReadInt() : Convert.ChangeType(r.ReadInt(), type);
                case Kind.Float: return type == typeof(double) ? r.ReadDouble() : Convert.ChangeType(r.ReadDouble(), type);
                case Kind.Enum: return ReadEnum(r, plan);
                case Kind.Nullable: return ReadValue(r, plan.Element);
                case Kind.Array:
                {
                    int count = r.ReadArrayHeader();
                    if (plan.Element == typeof(int))
                    {
                        var ints = new int[count];
                        for (int i = 0; i < count; i++) ints[i] = checked((int)r.ReadInt());
                        return ints;
                    }
                    Array array = Array.CreateInstance(plan.Element, count);
                    for (int i = 0; i < count; i++) array.SetValue(ReadValue(r, plan.Element), i);
                    return array;
                }
                case Kind.Collection: return ReadCollection(r, plan);
                case Kind.Dictionary: return ReadDictionary(r, plan);
                default: return ReadObject(r, plan);
            }
        }

        private static object ReadEnum(MsgPackReader r, Plan plan)
        {
            if (r.Peek() == MsgPackKind.String)
            {
                string name = r.ReadString();
                if (plan.EnumByName.TryGetValue(name, out object v)) return v;
                return Enum.Parse(plan.Type, name, true);   // "A, B" 같은 플래그 조합
            }
            return Enum.ToObject(plan.Type, r.ReadInt());
        }

        private static object ReadCollection(MsgPackReader r, Plan plan)
        {
            int count = r.ReadArrayHeader();
            Type listType = typeof(List<>).MakeGenericType(plan.Element);
            Type target = plan.Type.IsInterface || plan.Type.IsAbstract ? listType : plan.Type;
            object collection = Activator.CreateInstance(target);
            if (collection is IList list)
            {
                for (int i = 0; i < count; i++) list.Add(ReadValue(r, plan.Element));
                return collection;
            }
            MethodInfo add = target.GetMethod("Add", new[] { plan.Element })
                ?? throw new NotSupportedException($"{plan.Type.Name} cannot be filled from a save");
            var one = new object[1];
            for (int i = 0; i < count; i++)
            {
                one[0] = ReadValue(r, plan.Element);
                add.Invoke(collection, one);
            }
            return collection;
        }

        private static object ReadDictionary(MsgPackReader r, Plan plan)
        {
            int count = r.ReadMapHeader();
            Type dictType = typeof(Dictionary<,>).MakeGenericType(plan.Key, plan.Element);
            Type target = plan.Type.IsInterface || plan.Type.IsAbstract ? dictType : plan.Type;
            var dict = (IDictionary)Activator.CreateInstance(target);
            for (int i = 0; i < count; i++)
            {
                object key = ReadValue(r, plan.Key);
                dict[key] = ReadValue(r, plan.Element);
            }
            return dict;
        }

        private static object ReadObject(MsgPackReader r, Plan plan)
        {
            int count = r.ReadMapHeader();
            object instance = plan.Ctor == null ? plan.New() : null;
            object[] args = plan.Ctor == null ? null : new object[plan.CtorArgs];
            List<(Member member, object value)> later = plan.Ctor == null ? null : new List<(Member, object)>();
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString();
                if (name == null || !plan.ByName.TryGetValue(name, out Member m))
                {
                    r.Skip();   // 지금 모델에 없는 항목
                    continue;
                }
                object value = ReadValue(r, m.Type);
                if (instance != null)
                {
                    m.Set?.Invoke(instance, value);
                    continue;
                }
                if (m.CtorIndex >= 0) args[m.CtorIndex] = value;
                else later.Add((m, value));
            }
            if (instance != null) return instance;
            ParameterInfo[] parameters = plan.Ctor.GetParameters();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null) continue;
                if (parameters[i].HasDefaultValue) args[i] = parameters[i].DefaultValue;
                else if (parameters[i].ParameterType.IsValueType) args[i] = Activator.CreateInstance(parameters[i].ParameterType);
            }
            object built = plan.Ctor.Invoke(args);
            foreach ((Member member, object value) in later) member.Set?.Invoke(built, value);
            return built;
        }

        // 맨 앞 머리표 (이 파일이 메시지팩 세이브인지 알아보는 표시와 형식 판)
        public static readonly byte[] Magic = { (byte)'B', (byte)'B', (byte)'S', (byte)'V', 1 };

        public static bool HasMagic(byte[] data) => data.Length >= Magic.Length && !Magic.Where((b, i) => data[i] != b).Any();

        public static byte[] Pack<T>(T value)
        {
            var w = new MsgPackWriter();
            w.WriteRaw(Magic);
            Write(w, value);
            return w.ToArray();
        }

        public static T Unpack<T>(byte[] data)
        {
            if (!HasMagic(data)) throw new InvalidDataException("not a MessagePack save file");
            try
            {
                return Read<T>(new MsgPackReader(data, Magic.Length));
            }
            catch (Exception ex) when (ex is InvalidCastException || ex is FormatException || ex is OverflowException || ex is ArgumentException || ex is TargetInvocationException)
            {
                throw new InvalidDataException($"save file could not be read ({ex.Message})");
            }
        }
    }
}
