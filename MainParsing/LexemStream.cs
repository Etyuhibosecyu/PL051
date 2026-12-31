global using NStar.Core;
global using NStar.Dictionaries;
global using NStar.ExtLinq;
global using NStar.MathLib;
global using System;
global using System.Collections.Immutable;
global using System.IO;
global using static NStar.Core.Extents;
global using static PL051.NStar.BuiltInMemberCollections;
global using static PL051.NStar.NStarType;
global using static PL051.NStar.TypeChecks;
global using static PL051.NStar.TypeConverters;
global using static System.Math;
global using G = System.Collections.Generic;
global using String = NStar.Core.String;

namespace PL051.NStar;

public class LexemStream
{
	private const string RoundBracketDummy = "#RoundBracket#";
	private protected readonly List<Lexem> lexems;
	private protected readonly String input;
	private protected List<String>? errors;
	private readonly BlockStack? rootContainer;
	private protected int errorOccurred;
	private protected int pos;
	private int prevPos;
	private readonly Stack<Block> nestedBlocksChain = new();
	private int globalUnnamedIndex = 1;
	private protected readonly BlocksToJump blocksToJump = [];
	private protected readonly LexemGroup registeredTypes = [];
	private protected readonly LexemGroup parameterLists = [];
	private protected readonly TypeDictionary<Dictionary<String, int>> actualFunctionIndexes = [];
	private readonly TypeDictionary<int> actualConstructorIndexes = [];
	private int unknownIndex = 1;
	private int figureBk;
	private protected BuiltInMemberCollections C;

	private protected static readonly ImmutableArray<string> ClassStartLexemsList = ["\r\n", ";", "(", "{", "}"];
	private protected static readonly ImmutableArray<string> StopLexemsList = ["\r\n", ";", "{", "}"];
	private protected static readonly ImmutableArray<string> EscapedOperators
		= [.. BuiltInMemberCollections.EscapedOperators.Convert(x => OperatorPrefix + x)];
	private protected static readonly Mirror<char, char> BracketPairs = new() { { '(', ')' }, { '[', ']' }, { '{', '}' } };

	private protected LexemStream(List<Lexem> lexems, String input, List<String>? errors,
		int errorOccurred, BuiltInMemberCollections C, BlockStack? rootContainer = null)
	{
		this.lexems = lexems;
		this.input = input;
		this.errors = errors;
		this.rootContainer = rootContainer;
		this.errorOccurred = errorOccurred;
		this.C = C;
		pos = 0;
		prevPos = 0;
	}

	private protected LexemStream(LexemStream lexemStream) : this(lexemStream.lexems, lexemStream.input,
		lexemStream.errors, lexemStream.errorOccurred, lexemStream.C, lexemStream.rootContainer)
	{
		pos = lexemStream.pos;
		blocksToJump = lexemStream.blocksToJump;
		registeredTypes = lexemStream.registeredTypes;
		parameterLists = lexemStream.parameterLists;
		C = lexemStream.C;
	}

	public (List<Lexem> Lexems, String String, TreeBranch TopBranch, List<String>? ErrorsList, int errorOccurred,
		BuiltInMemberCollections C) Parse()
	{
		PreParse();
		return errorOccurred == 2 ? EmptySyntaxTree() : new MainParsing(this, errorOccurred).MainParse();
	}

	private void PreParse()
	{
		try
		{
			if (errorOccurred == 2)
				return;
			while (pos < lexems.Length)
			{
				PreParseIteration();
				if (errorOccurred == 2)
					return;
			}
			if (figureBk != 0)
			{
				GenerateMessage(0x9007, pos - 1);
				return;
			}
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			var targetPos = (pos >= lexems.Length) ? pos - 1 : pos;
			var errorMessage = GetWreckPosPrefix(0xF000, targetPos)
				+ ": compilation failed because of internal compiler error\r\n";
			(errors ??= []).Add(errorMessage + @" (see %TEMP%\PL051.NStar.log for details)");
			File.WriteAllLines((Environment.GetEnvironmentVariable("TEMP") ?? throw new InvalidOperationException())
				+ @"\PL051.NStar.log", [errorMessage, "The internal exception was:", ex.GetType().Name,
					"The internal exception message was:", ex.Message,
					"The underlying internal exception was:", ex.InnerException?.GetType().Name ?? NullString,
					"The underlying internal exception message was:", ex.InnerException?.Message ?? NullString]);
			errorOccurred = 2;
			return;
		}
	}

	private String GetWreckPosPrefix(ushort code, Index pos) =>
		"Technical wreck " + Convert.ToString(code, 16).ToUpper().PadLeft(4, '0')
		+ "in line " + lexems[pos].LineN.ToString() + " at position " + lexems[pos].Pos.ToString();

	private void PreParseIteration()
	{
		if (IsCurrentLexemKeyword("using"))
			Using();
		else if (IsCurrentLexemKeyword(nameof(Namespace)))
			Namespace();
		else if (IsLexemKeyword(pos, [nameof(Class), nameof(BlockType.Struct), nameof(BlockType.Interface), "Megaclass"]))
			Class();
		else if (IsCurrentLexemKeyword(nameof(Enum)))
			Enum();
		else if (IsCurrentLexemKeyword(nameof(Function)))
			Function();
		else if (IsCurrentLexemKeyword(nameof(Operator)))
			Operator();
		else if (IsCurrentLexemKeyword(nameof(Constructor)))
			Constructor();
		else if (pos + 2 < lexems.Length && lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "Record"
			&& lexems[pos + 1].Type == LexemType.Identifier && IsLexemOther(pos + 2, "("))
			Record();
		else if (IsCurrentLexemOther("{"))
		{
			BlockStack container = new(nestedBlocksChain);
			var unnamedIndex = (nestedBlocksChain.Length == 0) ? globalUnnamedIndex++ : nestedBlocksChain.Peek().UnnamedIndex++;
			if (C.UserDefinedTypes.TryGetValue((container, RoundBracketDummy), out var userDefinedType)
				&& C.UnnamedTypeStartIndexes.TryGetValue(container, out var containerStartIndexes)
				&& containerStartIndexes.Find(x => int.TryParse(x.AsSpan(1..), out var otherUnnamedIndex)
				&& otherUnnamedIndex == unnamedIndex) is var startIndex && startIndex is not null)
			{
				C.UserDefinedTypes.TryAdd((new BlockStack(nestedBlocksChain), startIndex), userDefinedType);
				nestedBlocksChain.Push(new(BlockType.Class, startIndex, 1));
			}
			else
				nestedBlocksChain.Push(new(BlockType.Unnamed, "#" + unnamedIndex, 1));
			figureBk++;
			pos++;
		}
		else if (IsCurrentLexemOther("}"))
		{
			if (figureBk == 0)
			{
				GenerateMessage(0x9008, pos);
				return;
			}
			else
			{
				nestedBlocksChain.Pop();
				C.UserDefinedTypes.Remove((new BlockStack(nestedBlocksChain), RoundBracketDummy));
				figureBk--;
			}
			pos++;
		}
		else
			pos++;
	}

	private void Using()
	{
		pos++;
		String name;
		var names = new List<String>();
		while (pos < lexems.Length - 1 && lexems[pos].Type == LexemType.Identifier
			&& lexems[pos + 1].Type == LexemType.Operator && lexems[pos + 1].String == ".")
		{
			names.Add(lexems[pos].String);
			pos += 2;
		}
		if (IsEnd())
			return;
		if (lexems[pos].Type == LexemType.Identifier)
		{
			name = String.Join(".", names.Append(lexems[pos].String));
			pos++;
		}
		else
			return;
		if (NotImplementedNamespaces.Contains(name))
		{
			GenerateMessage(0x900B, pos, name);
			return;
		}
		else if (OutdatedNamespaces.TryGetValue(name, out var useInstead))
		{
			GenerateMessage(0x900C, pos, name, useInstead);
			return;
		}
		else if (ReservedNamespaces.Contains(name))
		{
			GenerateMessage(0x900D, pos, name);
			return;
		}
		else if (!IsCurrentLexemTerminator())
		{
			return;
		}
		else if (!(Namespaces.Contains(name.ToString()) || IONamespaces.Contains(name.ToString())
			|| ImportedNamespaces.Contains(name)))
		{
			GenerateMessage(0x900E, pos, name);
			return;
		}
		else if (!C.ExplicitlyConnectedNamespaces.TryAdd(name))
		{
			GenerateMessage(0x900F, pos, name);
			return;
		}
		lexems.Remove(..pos);
		pos = 0;
	}

	private void Namespace()
	{
		pos++;
		String name;
		BlockStack container = new(nestedBlocksChain);
		var blockStart = pos - 1;
		var names = new List<String>();
		while (pos < lexems.Length - 1 && lexems[pos].Type == LexemType.Identifier
			&& lexems[pos + 1].Type == LexemType.Operator && lexems[pos + 1].String == ".")
		{
			ValidateOpenName();
			names.Add(lexems[pos].String);
			pos += 2;
		}
		if (IsEnd())
			return;
		if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateOpenName();
			name = String.Join(".", names.Add(lexems[pos].String));
			pos++;
		}
		else
		{
			name = "???" + unknownIndex++.ToString();
			GenerateMessage(0x0004, pos);
		}
		GetFigureBracketAndSetBlock(BlockType.Namespace, name, 0, () =>
		{
			C.UserDefinedNamespaces.Add((container.Length != 0
				? ((String)container.ToString()).Add('.') : "").AddRange(name));
			blocksToJump.Add((container, "Namespace", name, blockStart, pos));
		});
	}

	private void Class()
	{
		prevPos = pos;
		var attributes = TypeAttributes.None;
		String name;
		BlockStack container = new(nestedBlocksChain);
		var classKeywordPos = pos;
		GetClassStart(out var roundBracketAtStart);
		var blockStart = prevPos;
		attributes = (TypeAttributes)GetAccessMethod((int)attributes);
		var blockType = BlockType.Class;
		if (IsLexemKeyword(classKeywordPos, "Megaclass"))
		{
			attributes |= TypeAttributes.Static;
			if (lexems[prevPos].String == Static)
			{
				GenerateMessage(0x8012, prevPos);
				prevPos++;
			}
			else if (lexems[prevPos].String.AsSpan() is Abstract or Sealed)
			{
				GenerateMessage(0x0012, prevPos);
				prevPos++;
			}
		}
		else if (IsLexemKeyword(classKeywordPos, nameof(BlockType.Struct)))
		{
			blockType = BlockType.Struct;
			attributes |= TypeAttributes.Struct;
			if (lexems[prevPos].String.AsSpan() is Abstract or Sealed or Static)
			{
				GenerateMessage(0x0016, prevPos);
				prevPos++;
			}
		}
		else if (IsLexemKeyword(classKeywordPos, nameof(BlockType.Interface)))
		{
			blockType = BlockType.Interface;
			attributes |= TypeAttributes.Interface;
			if (lexems[prevPos].String.AsSpan() is Abstract or Sealed or Static)
			{
				GenerateMessage(0x0016, prevPos);
				prevPos++;
			}
		}
		else
			attributes |= (TypeAttributes)AddOneOfAttributes(new() { { Static, TypeAttributes.Static },
				{ Sealed, TypeAttributes.Sealed }, { Abstract, TypeAttributes.Abstract } });
		attributes |= (TypeAttributes)AddAttribute("partial", TypeAttributes.Partial);
		while (prevPos < pos)
		{
			GenerateMessage(0x0005, prevPos);
			prevPos++;
		}
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (roundBracketAtStart)
		{
			name = RoundBracketDummy;
			prevPos = pos;
			if (IsCurrentLexemOperator(":"))
			{
				if ((attributes & TypeAttributes.Static) == TypeAttributes.Static)
					GenerateMessage(0x0009, pos);
				pos++;
				var pos3 = pos;
				CloseBracket(ref pos, ")", ref errors);
				registeredTypes.Add((container, name, pos3, --pos));
			}
			var unnamedIndex = (nestedBlocksChain.Length == 0) ? globalUnnamedIndex : nestedBlocksChain.Peek().UnnamedIndex;
			C.UserDefinedTypes.TryAdd((container, name), new([], attributes, NullType, []));
			var savedContainer = container;
			SubscribeToChanges(name, savedContainer);
			if (!C.UnnamedTypeStartIndexes.TryGetValue(container, out var containerStartIndexes))
			{
				containerStartIndexes = [];
				C.UnnamedTypeStartIndexes.Add(container, containerStartIndexes);
			}
			String startIndex = "#" + unnamedIndex;
			containerStartIndexes.Add(startIndex);
			SubscribeToChanges(startIndex, savedContainer);
			blocksToJump.Add((container, blockType.ToString(), name, blockStart, prevPos));
			return;
		}
		else if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateOpenName();
			if (container.Length >= 2 && container.Peek().BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate
				&& container.SkipLast(1)[^1].BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate)
				GenerateMessage(0x801C, pos);
			var s = lexems[pos].String;
			if (PrimitiveTypes.ContainsKey(s) || ExtraTypes.ContainsKey(("", s)))
				ChangeNameAndGenerateError(0x0006, out name, s);
			else if (C.UserDefinedTypes.ContainsKey((container, s)))
				ChangeNameAndGenerateError(0x0007, out name, s);
			else
				CheckAdditionalNameConditions(0x0008, out name, s, s);
		}
		else
			ChangeNameAndGenerateError(0x0004, out name);
		pos++;
		prevPos = pos;
		if (IsEnd())
			return;
		if (IsCurrentLexemOperator(":"))
		{
			if ((attributes & TypeAttributes.Static) == TypeAttributes.Static)
				GenerateMessage(0x0009, pos);
			pos++;
			var pos3 = pos;
			while (pos < lexems.Length && (lexems[pos].Type == LexemType.Identifier
				|| IsLexemOperator(pos, [".", ","]) || IsLexemOther(pos, ["(", ")", "[", "]"])))
				pos++;
			registeredTypes.Add((container, name, pos3, pos));
		}
		GetFigureBracketAndSetBlock(blockType, name, attributes, () =>
		{
			C.UserDefinedTypes.Add((container, name), new([], attributes, NullType, []));
			blocksToJump.Add((container, blockType.ToString(), name, blockStart, prevPos));
		});
	}

	private void Record()
	{
		prevPos = pos;
		var attributes = TypeAttributes.Struct;
		String name;
		BlockStack container = new(nestedBlocksChain);
		GetClassStart(out var roundBracketAtStart);
		var blockStart = prevPos;
		attributes = (TypeAttributes)GetAccessMethod((int)attributes);
		while (prevPos < pos)
		{
			GenerateMessage(0x0005, prevPos);
			prevPos++;
		}
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (roundBracketAtStart)
		{
			name = RoundBracketDummy;
			prevPos = pos;
			if (IsCurrentLexemOperator(":"))
			{
				GenerateMessage(0x0013, pos);
				pos++;
				CloseBracket(ref pos, ")", ref errors);
				return;
			}
			var unnamedIndex = (nestedBlocksChain.Length == 0) ? globalUnnamedIndex : nestedBlocksChain.Peek().UnnamedIndex;
			C.UserDefinedTypes.TryAdd((container, name), new([], attributes, NullType, []));
			var savedContainer = container;
			SubscribeToChanges(name, savedContainer);
			if (!C.UnnamedTypeStartIndexes.TryGetValue(container, out var containerStartIndexes))
			{
				containerStartIndexes = [];
				C.UnnamedTypeStartIndexes.Add(container, containerStartIndexes);
			}
			String startIndex = "#" + unnamedIndex;
			containerStartIndexes.Add(startIndex);
			SubscribeToChanges(startIndex, savedContainer);
			blocksToJump.Add((container, nameof(Record), name, blockStart, prevPos));
			return;
		}
		else if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateOpenName();
			if (container.Length >= 2 && container.Peek().BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate
				&& container.SkipLast(1)[^1].BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate)
				GenerateMessage(0x801C, pos);
			var s = lexems[pos].String;
			if (PrimitiveTypes.ContainsKey(s) || ExtraTypes.ContainsKey(("", s)) || ImportedTypes.ContainsKey(("", s)))
				ChangeNameAndGenerateError(0x0006, out name, s);
			else if (C.UserDefinedTypes.ContainsKey((container, s)))
				ChangeNameAndGenerateError(0x0007, out name, s);
			else
				CheckAdditionalNameConditions(0x0008, out name, s, s);
		}
		else
			ChangeNameAndGenerateError(0x0004, out name);
		pos++;
		prevPos = pos;
		if (IsEnd())
			return;
		if (IsCurrentLexemOperator(":"))
		{
			GenerateMessage(0x0013, pos);
			pos++;
			while (pos < lexems.Length && (lexems[pos].Type == LexemType.Identifier
				|| IsLexemOperator(pos, [".", ","]) || IsLexemOther(pos, ["(", ")", "[", "]"])))
				pos++;
			return;
		}
		if (!IsCurrentLexemOther("("))
		{
			GenerateMessage(0x0014, pos);
			return;
		}
		var start = pos;
		pos++;
		CloseBracket(ref pos, ")", ref errors);
		if (pos - start > 2)
			parameterLists.Add((container, name, start + 1, pos - 1));
		if (pos >= lexems.Length)
		{
			GenerateUnexpectedEndError();
			return;
		}
		else if (!IsCurrentLexemOther("\r\n"))
			GenerateMessage(0x0015, pos);
		GetFigureBracketAndSetBlock(BlockType.Struct, name, attributes, () =>
		{
			C.UserDefinedTypes.Add((container, name), new([], attributes, NullType, []));
			blocksToJump.Add((container, nameof(Record), name, blockStart, pos));
		});
	}

	private void Enum()
	{
		prevPos = pos;
		var attributes = TypeAttributes.Enum;
		String name;
		BlockStack container = new(nestedBlocksChain);
		GetBlockStart();
		var blockStart = prevPos;
		attributes = (TypeAttributes)GetAccessMethod((int)attributes);
		while (prevPos < pos)
		{
			GenerateMessage(0x0005, prevPos);
			prevPos++;
		}
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateOpenName();
			if (container.Length >= 2 && container.Peek().BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate
				&& container.SkipLast(1)[^1].BlockType is BlockType.Class or BlockType.Struct
				or BlockType.Interface or BlockType.Delegate)
				GenerateMessage(0x801C, pos);
			var s = lexems[pos].String;
			if (PrimitiveTypes.ContainsKey(s) || ExtraTypes.ContainsKey(("", s)))
				ChangeNameAndGenerateError(0x0006, out name, s);
			else if (C.UserDefinedTypes.ContainsKey((container, s)))
				ChangeNameAndGenerateError(0x0007, out name, s);
			else
				CheckAdditionalNameConditions(0x0008, out name, s, s);
		}
		else
			ChangeNameAndGenerateError(0x0004, out name);
		pos++;
		prevPos = pos;
		if (IsEnd())
			return;
		if (IsCurrentLexemOperator(":"))
		{
			pos++;
			var pos3 = pos;
			while (pos < lexems.Length && (lexems[pos].Type == LexemType.Identifier
				|| IsLexemOperator(pos, [".", ","]) || IsLexemOther(pos, ["(", ")", "[", "]"])))
				pos++;
			registeredTypes.Add((container, name, pos3, pos));
		}
		GetFigureBracketAndSetBlock(BlockType.Class, name, attributes, () =>
		{
			C.UserDefinedTypes.Add((container, name), new([], attributes, NullType, []));
			blocksToJump.Add((container, nameof(BlockType.Enum), name, blockStart, prevPos));
		});
	}

	protected void SubscribeToChanges(String name, BlockStack container) => name.ListChanged += s =>
	{
		if (s.Length == 0)
			return;
		C.UserDefinedTypes[(container, s)] = C.UserDefinedTypes
			.Find(x => x.Key.Container.Equals(container) && x.Key.Type == s).Value;
		var nestedTypes = C.UserDefinedTypes.FindAll(x => x.Key.Container.Any(y => y.Name == s));
		foreach (var x in nestedTypes)
			C.UserDefinedTypes[x.Key] = x.Value;
		var properties = C.UserDefinedProperties.FindAll(x => x.Key.Any(y => y.Name == s));
		foreach (var x in properties)
			C.UserDefinedProperties[x.Key] = x.Value;
		var functions = C.UserDefinedMethods.FindAll(x => x.Key.Any(y => y.Name == s));
		foreach (var x in functions)
			C.UserDefinedMethods[x.Key] = x.Value;
		var functionIndexes = C.UserDefinedFunctionIndexes.FindAll(x => x.Key.Any(y => y.Name == s));
		foreach (var x in functionIndexes)
			C.UserDefinedFunctionIndexes[x.Key] = x.Value;
		var constructors = C.UserDefinedConstructors.FindAll(x => x.Key.Any(y => y.Name == s));
		foreach (var x in constructors)
			C.UserDefinedConstructors[x.Key] = x.Value;
		SubscribeToChanges(s, container);
	};

	private void Function()
	{
		prevPos = pos;
		var attributes = FunctionAttributes.None;
		List<NStarType> customAttributes = [];
		String name;
		BlockStack container = new(nestedBlocksChain);
		GetBlockStart();
		var blockStart = prevPos;
		attributes = (FunctionAttributes)GetAccessMethod((int)attributes);
		if (IsClass())
		{
			var mask = (IsPrevPosLexemKeyword(Static) ? 2 : 0) + (IsStatic() ? 1 : 0);
			if (mask == 3)
				GenerateMessage(0x8000, prevPos);
			if (mask >= 1)
				attributes |= FunctionAttributes.Static;
			if (mask >= 2)
				prevPos++;
		}
		else
			CheckKeywordAndGenerateError(0x000A, Static);
		if (IsPrevPosLexemKeyword("extern"))
		{
			var alreadyDefined = attributes & FunctionAttributes.Extern;
			if (alreadyDefined == FunctionAttributes.Private || (attributes & FunctionAttributes.Static) != 0)
				GenerateMessage(0x8026, prevPos);
			else if (alreadyDefined != 0)
				GenerateMessage(0x001F, prevPos);
			attributes |= FunctionAttributes.Static | FunctionAttributes.Extern;
			prevPos++;
			if (IsEnd() || lexems[prevPos].Type != LexemType.String)
				GenerateMessage(0x0020, prevPos);
			else if (lexems[prevPos].String == "\"\"")
			{
				GenerateMessage(0x0021, prevPos);
				prevPos++;
			}
			else
			{
				customAttributes.Add(new(DllImportAttributeBlockStack, [new(lexems[prevPos].String, 0, [])]));
				prevPos++;
			}
		}
		if (IsPrevPosLexemKeyword("new"))
			attributes |= (FunctionAttributes)AddAttribute("new", FunctionAttributes.New);
		if (IsPrevPosLexemKeyword(Sealed))
			attributes |= (FunctionAttributes)AddAttribute(Sealed, FunctionAttributes.Sealed);
		else if (IsPrevPosLexemKeyword(Abstract))
		{
			if (container.TryPeek(out var block) && block.BlockType == BlockType.Struct)
				GenerateMessage(0x0017, prevPos++);
			else
				attributes |= (FunctionAttributes)AddAttribute(Abstract, FunctionAttributes.Abstract);
		}
		attributes |= (FunctionAttributes)AddAttribute("multiconst", FunctionAttributes.Multiconst);
		if (IsPrevPosLexemKeyword(NullString))
			registeredTypes.Add((container, "", prevPos, ++prevPos));
		else if (lexems[prevPos].Type == LexemType.Identifier && lexems[prevPos].String == nameof(FunctionAttributes.IO))
		{
			attributes |= FunctionAttributes.IO;
			if (prevPos + 1 < pos && IsLexemKeyword(prevPos + 1, NullString))
			{
				registeredTypes.Add((container, "", prevPos, prevPos + 2));
				prevPos += 2;
			}
			else
				registeredTypes.Add((container, "", prevPos, pos));
		}
		else
			registeredTypes.Add((container, "", prevPos, pos));
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateOpenName();
			var s = lexems[pos].String;
			if (PublicFunctions.ContainsKey(s))
				ChangeNameAndGenerateError(0x000B, out name, s);
			else
				CheckAdditionalNameConditions(0x000D, out name, s);
		}
		else
			ChangeNameAndGenerateError(0x0004, out name);
		var t = registeredTypes[^1];
		t.Name = name;
		registeredTypes[^1] = t;
		pos++;
		if (IsEnd())
			return;
		if (IsCurrentLexemOther("("))
		{
			var start = pos;
			pos++;
			CloseBracket(ref pos, ")", ref errors);
			if (pos - start > 2)
				parameterLists.Add((container, name, start + 1, pos - 1));
			if (pos >= lexems.Length)
			{
				GenerateUnexpectedEndError();
				return;
			}
			else if (!((attributes & FunctionAttributes.New) == FunctionAttributes.Abstract
				|| (attributes & FunctionAttributes.Extern) == FunctionAttributes.Extern
				? IsCurrentLexemOther("\r\n") : IsCurrentLexemOperator("=>") || IsCurrentLexemOther("{")
				|| pos + 1 < lexems.Length && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, "{")))
				GenerateMessage(0x000E, pos);
		}
		GetFigureBracketAndSetBlock(BlockType.Function, name, attributes,
			() => SetFunctionBlock(attributes, name, container, blockStart, customAttributes));
	}

	private void Operator()
	{
		prevPos = pos;
		var attributes = FunctionAttributes.None;
		List<NStarType> customAttributes = [];
		String name;
		BlockStack container = new(nestedBlocksChain);
		GetBlockStart();
		var blockStart = prevPos;
		attributes = (FunctionAttributes)GetAccessMethod((int)attributes);
		if (!IsClass())
			GenerateMessage(0x001A, prevPos);
		else if (IsStatic())
			GenerateMessage(0x001B, prevPos);
		else if (IsPrevPosLexemKeyword(Static))
		{
			GenerateMessage(0x8025, prevPos);
			prevPos++;
		}
		attributes |= FunctionAttributes.Static;
		CheckKeywordAndGenerateError(0x0005, "new");
		CheckKeywordAndGenerateError(0x0005, Sealed);
		if (IsPrevPosLexemKeyword(Abstract))
		{
			if (container.TryPeek(out var block) && block.BlockType == BlockType.Struct)
				GenerateMessage(0x0017, prevPos++);
			else
				attributes |= (FunctionAttributes)AddAttribute(Abstract, FunctionAttributes.Abstract);
		}
		attributes |= (FunctionAttributes)AddAttribute("multiconst", FunctionAttributes.Multiconst);
		if (IsPrevPosLexemKeyword(NullString))
			registeredTypes.Add((container, "", prevPos, ++prevPos));
		else if (lexems[prevPos].Type == LexemType.Identifier && lexems[prevPos].String == nameof(FunctionAttributes.IO))
		{
			attributes |= FunctionAttributes.IO;
			if (prevPos + 1 < pos && IsLexemKeyword(prevPos + 1, NullString))
			{
				registeredTypes.Add((container, "", prevPos, prevPos + 2));
				prevPos += 2;
			}
			else
				registeredTypes.Add((container, "", prevPos, pos));
		}
		else
			registeredTypes.Add((container, "", prevPos, pos));
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (lexems[pos].Type != LexemType.Operator)
			ChangeNameAndGenerateError(0x001C, out name);
		else if (OverloadableOperators.Contains(lexems[pos].String))
			name = OperatorPrefix + lexems[pos].String;
		else if (lexems[pos].String == "!=")
			ChangeNameAndGenerateError(0x001D, out name);
		else
			ChangeNameAndGenerateError(0x001E, out name);
		var t = registeredTypes[^1];
		t.Name = name;
		registeredTypes[^1] = t;
		pos++;
		if (IsEnd())
			return;
		if (IsCurrentLexemOther("("))
		{
			var start = pos;
			pos++;
			CloseBracket(ref pos, ")", ref errors);
			if (pos - start > 2)
				parameterLists.Add((container, name, start + 1, pos - 1));
			if (pos >= lexems.Length)
			{
				GenerateUnexpectedEndError();
				return;
			}
			else if (!((attributes & FunctionAttributes.New) == FunctionAttributes.Abstract
				? IsCurrentLexemOther("\r\n") : IsCurrentLexemOperator("=>") || IsCurrentLexemOther("{")
				|| pos + 1 < lexems.Length && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, "{")))
				GenerateMessage(0x000E, pos);
		}
		GetFigureBracketAndSetBlock(BlockType.Function, name, attributes,
			() => SetFunctionBlock(attributes, name, container, blockStart, customAttributes));
	}

	private void SetFunctionBlock(FunctionAttributes attributes, String name, BlockStack container, int blockStart,
		List<NStarType> customAttributes)
	{
		C.UserDefinedMethods.TryAdd(container, []);
		var containerFunctions = C.UserDefinedMethods[container];
		if (!containerFunctions.TryGetValue(name, out var nameFunctions))
		{
			nameFunctions = [];
			containerFunctions.Add(name, nameFunctions);
		}
		if (containerFunctions.Sum(x => x.Value.Length) == CodeStyleRules.MaxFunctionsInClass
			&& CreateVar(blocksToJump.FindLastIndex(x => container.TryPeek(out var block)
			&& RedStarSoftLinq.Equals(x.Container, container.SkipLast(1)) && x.Name == block.Name), out var foundIndex) >= 0
			&& lexems[blocksToJump[foundIndex].End - 2].String == nameof(Class))
			GenerateMessage(0x8013, blocksToJump[foundIndex].End - 1, CodeStyleRules.MaxFunctionsInClass);
		nameFunctions.Add(new(container.TryPeek(out var block)
			&& block.BlockType is BlockType.Class or BlockType.Struct or BlockType.Interface or BlockType.Delegate
			&& !EscapedOperators.Contains(name.ToString())
			|| (attributes & FunctionAttributes.Extern) == FunctionAttributes.Extern ? name : RandomVarName().ToNString(),
			[], (new([new(BlockType.Primitive, "???", 1)]), NoBranches), attributes, [], customAttributes,
			new("type", 0, []) { Extra = new NStarType(container, NoBranches) }));
		blocksToJump.Add((container, nameof(Function), name, blockStart, pos));
		if (!(C.UserDefinedFunctionIndexes.TryGetValue(container, out var containerIndexes)
			&& actualFunctionIndexes.TryGetValue(container, out var dic)))
		{
			C.UserDefinedFunctionIndexes[container] = new() { { blockStart, 0 } };
			actualFunctionIndexes[container] = new() { { name, 1 } };
		}
		else if (!dic.TryGetValue(name, out var index))
		{
			containerIndexes.Add(blockStart, 0);
			dic.Add(name, 1);
		}
		else
		{
			containerIndexes.Add(blockStart, index);
			dic[name]++;
		}
	}

	private void Constructor()
	{
		if (!IsClass())
		{
			GenerateMessage(0x000F, pos);
			pos++;
			return;
		}
		prevPos = pos;
		var attributes = ConstructorAttributes.None;
		List<NStarType> customAttributes = [];
		BlockStack container = new(nestedBlocksChain);
		GetBlockStart();
		var blockStart = prevPos;
		attributes = (ConstructorAttributes)GetAccessMethod((int)attributes);
		var mask = (IsPrevPosLexemKeyword(Static) ? 2 : 0) + (IsStatic() ? 1 : 0);
		if (mask == 3)
			GenerateMessage(0x8000, prevPos);
		if (mask >= 1)
			attributes |= ConstructorAttributes.Static;
		if (mask >= 2)
			prevPos++;
		attributes |= (ConstructorAttributes)AddAttribute("multiconst", ConstructorAttributes.Multiconst);
		attributes |= (ConstructorAttributes)AddAttribute(Abstract, ConstructorAttributes.Abstract);
		if (lexems[prevPos].String == "implicit")
		{
			prevPos++;
			customAttributes.Add(ImplicitConversionAttributeType);
		}
		while (prevPos < pos)
		{
			GenerateMessage(0x0005, prevPos);
			prevPos++;
		}
		if (IsEnd())
			return;
		pos++;
		if (IsEnd())
			return;
		if (IsCurrentLexemOther("("))
		{
			var start = pos;
			pos++;
			CloseBracket(ref pos, ")", ref errors);
			if (pos - start > 2)
				parameterLists.Add((container, nameof(Constructor), start + 1, pos - 1));
			if (pos >= lexems.Length)
			{
				GenerateUnexpectedEndError();
				return;
			}
		}
		GetFigureBracketAndSetBlock(BlockType.Constructor, "", attributes, () =>
		{
			C.UserDefinedConstructors.TryAdd(container, []);
			C.UserDefinedConstructors[container].Add(new(attributes, [], [-1], customAttributes, null));
			blocksToJump.Add((container, nameof(Constructor), "", blockStart, pos));
			if (C.UserDefinedConstructorIndexes.TryGetValue(container, out var containerConstructorIndexes)
				&& actualConstructorIndexes.TryGetValue(container, out var index))
			{
				containerConstructorIndexes.Add(blockStart, index);
				actualConstructorIndexes[container]++;
			}
			else
			{
				C.UserDefinedConstructorIndexes[container] = new() { { blockStart, 0 } };
				actualConstructorIndexes[container] = 1;
			}
		});
	}

	private void CheckAdditionalNameConditions(ushort code, out String name, String s, params dynamic[] parameters)
	{
		if (nestedBlocksChain.Length >= 1 && nestedBlocksChain.Peek().BlockType is BlockType.Class or BlockType.Struct
			or BlockType.Interface or BlockType.Delegate && nestedBlocksChain.Peek().Name == s)
			ChangeNameAndGenerateError(code, out name, parameters);
		else if (IsReservedNamespaceOrType(s, out var errorPrefix))
			ChangeNameAndGenerateError(0x0010, out name, errorPrefix);
		else
			name = s;
	}

	private void CloseBracket(ref int pos, String bracket, ref List<String>? errors, int end = -1)
	{
		while (pos < ((end == -1) ? lexems.Length : end))
		{
			if (lexems[pos].Type != LexemType.Other)
			{
				pos++;
				continue;
			}
			var s = lexems[pos].String;
			if (s == bracket)
			{
				pos++;
				return;
			}
			else if (s.Length == 1 && s[0] is '(' or '[' or '{')
			{
				pos++;
				CloseBracket(ref pos, "" + BracketPairs.GetValue(s[0]), ref errors);
			}
			else if (s.Length == 1 && s[0] is ')' or ']' or '}' || bracket != "}" && s == "\r\n")
			{
				GenerateMessage(0x9011, pos, bracket);
				return;
			}
			else
				pos++;
		}
		return;
	}

	private bool IsEnd()
	{
		if (pos >= lexems.Length)
		{
			GenerateUnexpectedEndError();
			return true;
		}
		return false;
	}

	private protected void ValidateOpenName()
	{
		if (CodeStyleRules.TestEnvironment)
			return;
		if (lexems[pos].String.Length == 1)
			GenerateMessage(0x8018, pos, false);
		else if (lexems[pos].String.ToHashSet().ExceptWith("0123456789_").Length == 1)
			GenerateMessage(0x801A, pos, false);
		if (char.IsLower(lexems[pos].String[0]))
			GenerateMessage(0x801B, pos, false);
	}

	private void GenerateMessage(ushort code, Index pos, params dynamic[] parameters)
	{
		C.GenerateMessage(ref errors, code, lexems[pos].LineN, lexems[pos].Pos, parameters);
		if (code >> 12 != 0x8 && errorOccurred == 0)
			errorOccurred = 1;
		if (code >> 12 == 0x9)
			errorOccurred = 2;
	}

	private void GenerateUnexpectedEndError() =>
		C.GenerateMessage(ref errors, 0x0000, lexems[pos - 1].LineN, lexems[pos - 1].Pos + lexems[pos - 1].String.Length);

	public (List<Lexem> Lexems, String String, TreeBranch TopBranch, List<String>? ErrorsList,
		int errorOccurred, BuiltInMemberCollections C) EmptySyntaxTree() =>
		(lexems, input, TreeBranch.DoNotAdd(), errors, errorOccurred, C);

	private bool IsClass() => nestedBlocksChain.Length != 0 && nestedBlocksChain.TryPeek(out var block)
		&& (block.BlockType is BlockType.Class or BlockType.Struct || block.BlockType == BlockType.Unnamed
		&& C.UserDefinedTypes.ContainsKey((new(nestedBlocksChain.SkipLast(1)), RoundBracketDummy)));

	private bool IsStatic() =>
		(C.UserDefinedTypes[SplitType(nestedBlocksChain)].Attributes & TypeAttributes.Static) == TypeAttributes.Static;

	private void GetBlockStart()
	{
		while (prevPos > 0)
		{
			prevPos--;
			if (lexems[prevPos].Type == LexemType.Other && IsStopLexem(prevPos))
			{
				prevPos++;
				break;
			}
		}
	}

	private void GetClassStart(out bool roundBracket)
	{
		while (prevPos > 0)
		{
			prevPos--;
			if (lexems[prevPos].Type == LexemType.Other && (IsStopLexem(prevPos) || lexems[prevPos].String == "("))
			{
				roundBracket = lexems[prevPos].String == "(";
				prevPos++;
				return;
			}
		}
		roundBracket = false;
	}

	private int GetAccessMethod(int attributes)
	{
		if (IsLexemKeyword(prevPos, ["private", "protected"]))
		{
			if (nestedBlocksChain.Length != 0 && nestedBlocksChain.Peek().BlockType == BlockType.Class)
				attributes |= (lexems[prevPos].String == "private") ? 2 : 4;
			else
				GenerateMessage(0x000C, prevPos);
			prevPos++;
		}
		else if (IsPrevPosLexemKeyword("internal"))
		{
			attributes |= 6;
			prevPos++;
		}
		else
			CheckKeywordAndGenerateError(0x0015, "public");
		return attributes;
	}

	private void CheckKeywordAndGenerateError(ushort code, String string_)
	{
		if (IsPrevPosLexemKeyword(string_))
		{
			GenerateMessage(code, prevPos);
			prevPos++;
		}
	}

	private dynamic AddOneOfAttributes(Dictionary<String, dynamic> attributes)
	{
		if (lexems[prevPos].Type == LexemType.Keyword && attributes.TryGetValue(lexems[prevPos].String, out var value))
		{
			prevPos++;
			return value;
		}
		return 0;
	}

	private dynamic AddAttribute(String string_, dynamic mask)
	{
		if (lexems[prevPos].String == string_)
		{
			prevPos++;
			return mask;
		}
		return 0;
	}

	private void GetFigureBracketAndSetBlock(BlockType blockType, String name, dynamic attributes, Action action)
	{
		if (IsEnd())
			return;
		if (blockType is BlockType.Class or BlockType.Struct && !(IsCurrentLexemOther("{")
			|| pos + 1 < lexems.Length && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, "{"))
			&& !(blockType == BlockType.Struct && IsLexemOther(pos - 1, ")")))
		{
			GenerateMessage(0x0011, pos);
			while (pos < lexems.Length && !(lexems[pos].Type == LexemType.Other
				&& (lexems[pos].String == "{" || lexems[pos].String == "\r\n")))
				pos++;
		}
		if (IsEnd())
			return;
		if (!(blockType == BlockType.Function && (attributes & FunctionAttributes.New) == FunctionAttributes.Abstract
			|| blockType == BlockType.Struct && IsLexemOther(pos - 1, ")")) && (IsCurrentLexemOther("{")
			|| pos + 1 < lexems.Length && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, "{")))
		{
			nestedBlocksChain.Push(new(blockType, name, 1));
			figureBk++;
		}
		action();
		if (IsCurrentLexemOperator("=>"))
		{
			pos++;
			return;
		}
		while (IsLexemOtherNoEnd("\r\n"))
			pos++;
		if (pos < lexems.Length && !IsCurrentLexemOther("}"))
			pos++;
	}

	private void ChangeNameAndGenerateError(ushort code, out String name, params dynamic[] parameters)
	{
		name = "???" + unknownIndex++.ToString();
		GenerateMessage(code, pos, parameters);
	}

	private static bool IsReservedNamespaceOrType(String s, out String errorPrefix)
	{
		if (IsNotImplementedNamespace(s) || IsReservedNamespace(s) || IsNotImplementedType("", s) || IsReservedType("", s)
			|| IsNotImplementedMember(new(), s) || IsReservedMember(new(), s))
		{
			errorPrefix = "identifier \"" + s;
			return true;
		}
		else if (IsNotImplementedEndOfIdentifier(s, out var s2) || IsReservedEndOfIdentifier(s, out s2))
		{
			errorPrefix = "end of identifier \"" + s2;
			return true;
		}
		errorPrefix = [];
		return false;
	}

	public bool IsLexemKeyword(int pos, string @string) =>
		lexems[pos].Type == LexemType.Keyword && lexems[pos].String == @string;

	public bool IsLexemKeyword(int pos, String @string) =>
		lexems[pos].Type == LexemType.Keyword && lexems[pos].String == @string;

	public bool IsLexemKeyword(int pos, G.IEnumerable<string> strings) =>
		lexems[pos].Type == LexemType.Keyword && strings.Contains(lexems[pos].String.ToString());

	public bool IsLexemOperator(int pos, string @string) =>
		lexems[pos].Type == LexemType.Operator && lexems[pos].String == @string;

	public bool IsLexemOperator(int pos, String @string) =>
		lexems[pos].Type == LexemType.Operator && lexems[pos].String == @string;

	public bool IsLexemOperator(int pos, G.IEnumerable<string> strings) =>
		lexems[pos].Type == LexemType.Operator && strings.Contains(lexems[pos].String.ToString());

	public bool IsLexemOther(int pos, string @string) => lexems[pos].Type == LexemType.Other && lexems[pos].String == @string;

	public bool IsLexemOther(int pos, String @string) => lexems[pos].Type == LexemType.Other && lexems[pos].String == @string;

	public bool IsLexemOther(int pos, G.IEnumerable<string> strings) =>
		lexems[pos].Type == LexemType.Other && strings.Contains(lexems[pos].String.ToString());

	public bool IsLexemOtherNoEnd(String @string) => pos < lexems.Length && IsLexemOther(pos, @string);

	public bool IsCurrentLexemKeyword(string @string) => IsLexemKeyword(pos, @string);

	public bool IsCurrentLexemKeyword(String @string) => IsLexemKeyword(pos, @string);

	public bool IsCurrentLexemOperator(string @string) => IsLexemOperator(pos, @string);

	public bool IsCurrentLexemOperator(String @string) => IsLexemOperator(pos, @string);

	public bool IsCurrentLexemOther(string @string) => IsLexemOther(pos, @string);

	public bool IsCurrentLexemOther(String @string) => IsLexemOther(pos, @string);

	public bool IsCurrentLexemTerminator()
	{
		if (IsLexemOther(pos, "\r\n"))
		{
			pos++;
			return true;
		}
		return false;
	}

	public bool IsStopLexem(int localPos = int.MinValue)
	{
		if (localPos == int.MinValue)
			localPos = pos;
		if (IsLexemOther(localPos, StopLexemsList))
			return true;
		return false;
	}

	private bool IsPrevPosLexemKeyword(String string_) => IsLexemKeyword(prevPos, string_);

	private protected static bool IsValidBaseClass(TypeAttributes attributes) =>
		(attributes & TypeAttributes.Delegate) is TypeAttributes.None or TypeAttributes.Abstract or TypeAttributes.Interface;

	private protected static bool IsValidInterface(TypeAttributes attributes) =>
		(attributes & TypeAttributes.Delegate) == TypeAttributes.Interface;

	public static implicit operator LexemStream((List<Lexem> Lexems, String String, List<String> ErrorsList,
		int ErrorOccurred, BuiltInMemberCollections C) x) => new(x.Lexems, x.String, x.ErrorsList, x.ErrorOccurred, x.C);

	public static implicit operator LexemStream(CodeSample x) => ((List<Lexem> Lexems, String String, List<String> ErrorsList,
		int ErrorOccurred, BuiltInMemberCollections C))x;

	public static implicit operator (List<Lexem> Lexems, String String, TreeBranch TopBranch, List<String>? ErrorsList,
		int ErrorOccurred, BuiltInMemberCollections C)(LexemStream x) => x.Parse();
}
