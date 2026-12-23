using Newtonsoft.Json;
using NStar.Core;
using NStar.Mpir;
using RedStarMath;
using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using static PL051.NStar.NStarType;
using static PL051.NStar.TypeConverters;
using static System.Math;
using Complex = RedStarMath.Complex;
using String = NStar.Core.String;

namespace PL051.NStar;

public static class JsonConverters
{
	public static JsonSerializerSettings SerializerSettings { get; } = new()
	{
		Converters = [new StringConverter(), new EnumerableConverter(), new TypeConverter(), new TupleConverter(),
			new LongDeccomplexConverter(), new LongComplexConverter(), new DeccomplexConverter(), new ComplexConverter(),
			new LongDecimalConverter(), new LongRealConverter(), new DecimalConverter(), new DoubleConverter(),
			new MpuTConverter(), new MpzTConverter(), new CharConverter(), new ValueTypeConverter(), new ClassConverter()]
	};

	public class CharConverter : JsonConverter<char>
	{
		public override char ReadJson(JsonReader reader, Type objectType, char existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, char value, JsonSerializer serializer) =>
			writer.WriteRaw("'" + value + "'");
	}

	public class ClassConverter : JsonConverter<IClass>
	{
		public override IClass? ReadJson(JsonReader reader, Type objectType, IClass? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();
		public override void WriteJson(JsonWriter writer, IClass? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			var netType = value.GetType();
			writer.WriteRaw("new " + ((String)netType.Name).GetBefore('`') + "(");
			List<Type> types = [];
			for (var baseType = netType; baseType is not null; baseType = baseType.BaseType)
				types.Add(baseType);
			ListHashSet<PropertyInfo> hs = new(new EComparer<PropertyInfo>((x, y) => x.Name == y.Name,
				x => x.Name.GetHashCode()));
			foreach (var x in types.Reverse())
				hs.AddRange(x.GetProperties());
			var en = hs.GetEnumerator();
			if (!en.MoveNext())
			{
				writer.WriteRaw(")");
				return;
			}
			writer.WriteRaw(JsonConvert.SerializeObject(en.Current.GetValue(value), SerializerSettings));
			while (en.MoveNext())
				writer.WriteRaw(", " + JsonConvert.SerializeObject(en.Current.GetValue(value), SerializerSettings));
			writer.WriteRaw(")");
		}
	}

	public class LongDeccomplexConverter : JsonConverter<LongDeccomplex>
	{
		public override LongDeccomplex ReadJson(JsonReader reader, Type objectType, LongDeccomplex existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, LongDeccomplex value, JsonSerializer serializer) =>
			writer.WriteRaw(value.ToString(false).ToString());
	}

	public class LongComplexConverter : JsonConverter<LongComplex>
	{
		public override LongComplex ReadJson(JsonReader reader, Type objectType, LongComplex existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, LongComplex value, JsonSerializer serializer) =>
			writer.WriteRaw(value.ToString(false).ToString());
	}

	public class DeccomplexConverter : JsonConverter<Deccomplex>
	{
		public override Deccomplex ReadJson(JsonReader reader, Type objectType, Deccomplex existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, Deccomplex value, JsonSerializer serializer) =>
			writer.WriteRaw(value.ToString(false).ToString());
	}

	public class ComplexConverter : JsonConverter<Complex>
	{
		public override Complex ReadJson(JsonReader reader, Type objectType, Complex existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, Complex value, JsonSerializer serializer) =>
			writer.WriteRaw(value.ToString(false).ToString());
	}

	public class LongDecimalConverter : JsonConverter<LongDecimal>
	{
		public override LongDecimal ReadJson(JsonReader reader, Type objectType, LongDecimal existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, LongDecimal value, JsonSerializer serializer)
		{
			if (LongDecimal.IsPositiveInfinity(value))
			{
				writer.WriteRaw("Infty");
				return;
			}
			if (LongDecimal.IsNegativeInfinity(value))
			{
				writer.WriteRaw("-Infty");
				return;
			}
			if (LongDecimal.IsNaN(value))
			{
				writer.WriteRaw("Uncty");
				return;
			}
			writer.WriteRaw(value.ToString());
		}
	}

	public class LongRealConverter : JsonConverter<LongReal>
	{
		public override LongReal ReadJson(JsonReader reader, Type objectType, LongReal existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, LongReal value, JsonSerializer serializer)
		{
			if (LongReal.IsPositiveInfinity(value))
			{
				writer.WriteRaw("Infty");
				return;
			}
			if (LongReal.IsNegativeInfinity(value))
			{
				writer.WriteRaw("-Infty");
				return;
			}
			if (LongReal.IsNaN(value))
			{
				writer.WriteRaw("Uncty");
				return;
			}
			writer.WriteRaw(value.ToString());
		}
	}

	public class DecimalConverter : JsonConverter<decimal>
	{
		public override decimal ReadJson(JsonReader reader, Type objectType, decimal existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, decimal value, JsonSerializer serializer) =>
			writer.WriteRaw(value.ToString());
	}

	public class DoubleConverter : JsonConverter<double>
	{
		public override double ReadJson(JsonReader reader, Type objectType, double existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, double value, JsonSerializer serializer)
		{
			if (value is double.PositiveInfinity)
			{
				writer.WriteRaw("Infty");
				return;
			}
			if (value is double.NegativeInfinity)
			{
				writer.WriteRaw("-Infty");
				return;
			}
			if (value is double.NaN)
			{
				writer.WriteRaw("Uncty");
				return;
			}
			if (value is double.NegativeZero)
			{
				writer.WriteRaw("0");
				return;
			}
			var truncated = unchecked((long)Truncate(value));
#pragma warning disable IDE0079 // Удалить ненужное подавление
#pragma warning disable S1244
			if (truncated == value)
#pragma warning restore S1244
#pragma warning restore IDE0079 // Удалить ненужное подавление
				writer.WriteValue(truncated);
			else
				writer.WriteValue(value);
		}
	}

	public class EnumerableConverter : JsonConverter<IEnumerable>
	{
		public override IEnumerable? ReadJson(JsonReader reader, Type objectType, IEnumerable? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();

		public override void WriteJson(JsonWriter writer, IEnumerable? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			var en = value.GetEnumerator();
			if (!en.MoveNext())
			{
				writer.WriteRaw("()");
				return;
			}
			writer.WriteRaw("(" + JsonConvert.SerializeObject(en.Current, SerializerSettings));
			while (en.MoveNext())
				writer.WriteRaw(", " + JsonConvert.SerializeObject(en.Current, SerializerSettings));
			writer.WriteRaw(")");
		}
	}

	public class MpuTConverter : JsonConverter<MpuT>
	{
		public override MpuT ReadJson(JsonReader reader, Type objectType, MpuT? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, MpuT? value, JsonSerializer serializer) =>
			writer.WriteRaw(value?.ToString());
	}

	public class MpzTConverter : JsonConverter<MpzT>
	{
		public override MpzT ReadJson(JsonReader reader, Type objectType, MpzT? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotImplementedException();
		public override void WriteJson(JsonWriter writer, MpzT? value, JsonSerializer serializer) =>
			writer.WriteRaw(value?.ToString());
	}

	public class StringConverter : JsonConverter<String>
	{
		public override String? ReadJson(JsonReader reader, Type objectType, String? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();

		public override void WriteJson(JsonWriter writer, String? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			if (value.GetAfter('\"').Contains(item: '\"') && value.TryTakeIntoRawQuotes(out var rawString))
				writer.WriteRaw(rawString.ToString());
			else if (!value.GetAfter('\\').Contains(item: '\\'))
				writer.WriteRaw(value.TakeIntoQuotes().ToString());
			else
				writer.WriteRaw(value.TakeIntoVerbatimQuotes().ToString());
		}
	}

	public class TupleConverter : JsonConverter<ITuple>
	{
		public override ITuple? ReadJson(JsonReader reader, Type objectType, ITuple? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();

		public override void WriteJson(JsonWriter writer, ITuple? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			var outputArray = new string[value.Length];
			for (var i = 0; i < outputArray.Length; i++)
				outputArray[i] = JsonConvert.SerializeObject(value[i], SerializerSettings);
			writer.WriteRaw("(" + string.Join(", ", outputArray) + ")");
		}
	}

	public class TypeConverter : JsonConverter<Type>
	{
		public override Type ReadJson(JsonReader reader, Type objectType, Type? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();
		public override void WriteJson(JsonWriter writer, Type? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			writer.WriteRaw(TypeMappingBack(value, [], [], []).ToString());
		}
	}

	public class ValueTypeConverter : JsonConverter<ValueType>
	{
		public override ValueType? ReadJson(JsonReader reader, Type objectType, ValueType? existingValue,
			bool hasExistingValue, JsonSerializer serializer) => throw new NotSupportedException();

		public override void WriteJson(JsonWriter writer, ValueType? value, JsonSerializer serializer)
		{
			if (value is null)
			{
				writer.WriteNull();
				return;
			}
			var type = value.GetType();
			var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (fields.Length == 1 && type.GetCustomAttribute<InlineArrayAttribute>() is InlineArrayAttribute attribute
				&& value.GetType().GetMethod("ToList", BindingFlags.Instance | BindingFlags.Public) is var method
				&& method is not null)
			{
				var length = type.GetGenericArguments().Length == 0
					? (int?)type.GetField("_size", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null)
					?? throw new InvalidOperationException(PropertyNameError) : attribute.Length;
				var list = method.Invoke(value, null)
					?? throw new InvalidOperationException(PropertyNameError);
				var getValue = list.GetType().GetMethod("get_Item", [typeof(int), typeof(bool)])
					?? throw new InvalidOperationException(PropertyNameError);
				writer.WriteRaw("(");
				var items = new string[length];
				for (var i = 0; i < length; i++)
				{
					items[i] = JsonConvert.SerializeObject(getValue.Invoke(list, [i, false]), SerializerSettings);
				}
				writer.WriteRaw(string.Join(", ", items));
				writer.WriteRaw(")");
				return;
			}
			var outputArray = new string[fields.Length];
			for (var i = 0; i < fields.Length; i++)
			{
				var x = fields[i];
				if (x.DeclaringType == typeof(bool))
					outputArray[i] = value.ToString()!.ToLowerInvariant();
				else if (x.FieldType == type)
					outputArray[i] = value.ToString()!;
				else
					outputArray[i] = JsonConvert.SerializeObject(x.GetValue(value), SerializerSettings);
			}
			var joined = string.Join(", ", outputArray);
			writer.WriteRaw(fields.Length == 1 ? joined : "(" + joined + ")");
		}
	}
}
