using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using LocalMods;

namespace Stacking
{
    // Bind the feature schema once, then compare mutable values through field
    // delegates. Conditions are values even when a loaded save gives each item its own.
    internal static class FeatureComparison
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo[] featureSchema = typeof(ItemFeature).GetFields(Own);
        private static readonly FieldInfo[] conditionSchema = typeof(ItemCondition).GetFields(Own);
        private static readonly FieldInfo[] featureConditions = Array.FindAll(featureSchema,
            field => field.FieldType == typeof(ItemCondition));
        private static readonly MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", Own);
        private static FieldComparison[] featureFields, conditionFields;
        private static Func<object, object> copy;
        private static bool reflectionOnly, copyReflectionOnly, conditionsLooked;

        private abstract class FieldComparison
        {
            internal readonly string Name;
            protected FieldComparison(FieldInfo field) => Name = field.Name;
            internal abstract bool Equal(object left, object right);
            internal abstract object Read(object value);
        }

        private sealed class PlainField<T> : FieldComparison
        {
            private readonly Func<object, T> read;
            internal PlainField(FieldInfo field) : base(field) => read = CachedFieldReader.Instance<object, T>(field);
            internal override object Read(object value) => read(value);
            internal override bool Equal(object left, object right) =>
                EqualityComparer<T>.Default.Equals(read(left), read(right));
        }

        private sealed class SingleField : FieldComparison
        {
            private readonly Func<object, float> read;
            internal SingleField(FieldInfo field) : base(field) =>
                read = CachedFieldReader.Instance<object, float>(field);
            internal override object Read(object value) => read(value);
            internal override bool Equal(object left, object right)
            {
                float a = read(left), b = read(right);
                return BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b)
                    || TextEqual(a, b);
            }
        }

        private sealed class DoubleField : FieldComparison
        {
            private readonly Func<object, double> read;
            internal DoubleField(FieldInfo field) : base(field) =>
                read = CachedFieldReader.Instance<object, double>(field);
            internal override object Read(object value) => read(value);
            internal override bool Equal(object left, object right)
            {
                // Equal bits avoid allocation; text equality also keeps signed zero
                // and different NaN bit patterns equal to themselves.
                double a = read(left), b = read(right);
                return BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b)
                    || TextEqual(a, b);
            }
        }

        private sealed class ObjectField<T> : FieldComparison
        {
            private readonly Func<object, T> read;
            internal ObjectField(FieldInfo field) : base(field) => read = CachedFieldReader.Instance<object, T>(field);
            internal override object Read(object value) => read(value);
            internal override bool Equal(object left, object right)
            {
                return ObjectsEqual(read(left), read(right));
            }
        }

        private sealed class ReflectionField : FieldComparison
        {
            private readonly FieldInfo field;
            internal ReflectionField(FieldInfo field) : base(field) => this.field = field;
            internal override object Read(object value) => field.GetValue(value);
            internal override bool Equal(object left, object right)
            {
                object a = field.GetValue(left), b = field.GetValue(right);
                return Plain(field.FieldType) ? TextEqual(a, b) : ObjectsEqual(a, b);
            }
        }

        internal static bool Equal(ItemFeature left, ItemFeature right)
        {
            if (left == null || right == null)
                return false;
            if (!reflectionOnly)
            {
                try
                {
                    if (featureFields == null)
                        featureFields = Bind(featureSchema, true);
                    return EqualFields(featureFields, left, right);
                }
                catch (Exception error)
                {
                    reflectionOnly = true;
                    featureFields = Reflect(featureSchema, true);
                    conditionFields = null;
                    conditionsLooked = false;
                    EngineRules.Report("feature readers", "feature readers failed; price labels use reflection "
                        + "for the rest of this session. " + error.GetType().Name);
                }
            }
            return EqualFields(featureFields, left, right);
        }

        internal static ItemFeature Copy(ItemFeature source)
        {
            ItemFeature result = (ItemFeature)CopyObject(source);
            // Conditions are mutable too: a shallow feature clone would let a use
            // rewrite both the unit and the recorded state of its remainder.
            foreach (FieldInfo field in featureConditions)
            {
                object condition = field.GetValue(source);
                if (condition != null)
                    field.SetValue(result, CopyObject(condition));
            }
            return result;
        }

        internal static void Describe(ItemFeature a, ItemFeature b, string category, int index,
            ref DifferenceDetail.Writer writer)
        {
            // Equal binds the readers, including their established reflection fallback.
            Equal(a, b);
            foreach (FieldComparison field in featureFields)
            {
                if (field.Equal(a, b))
                    continue;
                object first = field.Read(a), second = field.Read(b);
                if (first is ItemCondition left && second is ItemCondition right && conditionFields != null)
                {
                    foreach (FieldComparison child in conditionFields)
                        if (!child.Equal(left, right))
                            writer.Add(category, field.Name, child.Read(left), child.Read(right), child.Name, index);
                }
                else
                    writer.Add(category, field.Name, first is ItemCondition ? "present" : first,
                        second is ItemCondition ? "present" : second, index: index);
            }
        }

        private static object CopyObject(object source)
        {
            if (!copyReflectionOnly)
            {
                try
                {
                    if (copy == null)
                        copy = BindCopy();
                    return copy(source);
                }
                catch (Exception error)
                {
                    copyReflectionOnly = true;
                    EngineRules.Report("feature copy", "the feature copy reader failed; split units use reflection "
                        + "to keep their price labels for the rest of this session. " + error.GetType().Name);
                }
            }
            return clone.Invoke(source, null);
        }

        private static Func<object, object> BindCopy() =>
            (Func<object, object>)Delegate.CreateDelegate(typeof(Func<object, object>), clone);

        internal static bool TextEqual(object left, object right) =>
            left == null || right == null ? left == null && right == null
                : Convert.ToString(left, CultureInfo.InvariantCulture)
                    == Convert.ToString(right, CultureInfo.InvariantCulture);

        private static bool ObjectsEqual(object left, object right)
        {
            if (left == null || right == null)
                return left == null && right == null;
            if (!(left is ItemCondition) || !(right is ItemCondition))
                return false;
            if (!conditionsLooked)
            {
                conditionFields = BindConditions();
                conditionsLooked = true;
            }
            return conditionFields != null && EqualFields(conditionFields, left, right);
        }

        private static bool EqualFields(FieldComparison[] fields, object left, object right)
        {
            foreach (FieldComparison field in fields)
                if (!field.Equal(left, right))
                    return false;
            return true;
        }

        private static bool Plain(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string);

        private static FieldComparison[] BindConditions()
        {
            foreach (FieldInfo field in conditionSchema)
                if (!Plain(field.FieldType))
                    return null; // An unfamiliar reference could carry state that cannot be compared safely.
            return reflectionOnly ? Reflect(conditionSchema, false) : Bind(conditionSchema, false);
        }

        private static FieldComparison[] Reflect(FieldInfo[] schema, bool skipOwner)
        {
            var fields = new List<FieldComparison>();
            foreach (FieldInfo field in schema)
                if (!skipOwner || field.Name != nameof(ItemFeature.parentItemUniqueId))
                    fields.Add(new ReflectionField(field));
            return fields.ToArray();
        }

        private static FieldComparison[] Bind(FieldInfo[] schema, bool skipOwner)
        {
            var fields = new List<FieldComparison>();
            MethodInfo create = typeof(FeatureComparison).GetMethod(nameof(CreateField),
                BindingFlags.Static | BindingFlags.NonPublic);
            foreach (FieldInfo field in schema)
            {
                if (skipOwner && field.Name == nameof(ItemFeature.parentItemUniqueId))
                    continue;
                fields.Add((FieldComparison)create.MakeGenericMethod(field.FieldType)
                    .Invoke(null, new object[] { field }));
            }
            return fields.ToArray();
        }

        private static FieldComparison CreateField<T>(FieldInfo field)
        {
            if (field.FieldType == typeof(float))
                return new SingleField(field);
            if (field.FieldType == typeof(double))
                return new DoubleField(field);
            return Plain(field.FieldType) ? new PlainField<T>(field) : new ObjectField<T>(field);
        }
    }
}
