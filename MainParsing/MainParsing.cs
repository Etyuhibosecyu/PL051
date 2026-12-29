using NStar.Mpir;
using RedStarMath;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace PL051.NStar;

public partial class MainParsing : LexemStream
{
	private const int MaxFunctionParameters = 16;
	private const int MaxTupleItems = 256;
	private const string AndExpr = nameof(AndExpr);
	private const string AssignedExpr = nameof(AssignedExpr);
	private const string Assignment = nameof(Assignment);
	private const string AssociativeArray = "associativeArray";
	private const string BitwiseAndExpr = nameof(BitwiseAndExpr);
	private const string BitwiseOrExpr = nameof(BitwiseOrExpr);
	private const string BitwiseShiftExpr = nameof(BitwiseShiftExpr);
	private const string BitwiseXorExpr = nameof(BitwiseXorExpr);
	private const string CharsAllowedInNumber = ".Ee+-";
	private const string ComparedExpr = nameof(ComparedExpr);
	private const string Declaration = nameof(Declaration);
	private const string DeclarationAssignment = nameof(DeclarationAssignment);
	private const string EquatedExpr = nameof(EquatedExpr);
	private const string HypernameClosing = nameof(HypernameClosing);
	private const string HypernameNotCall = nameof(HypernameNotCall);
	private const string HypernameNotCallClosing = nameof(HypernameNotCallClosing);
	private const string HypernameNotCallIndexes = nameof(HypernameNotCallIndexes);
	private const string HypernameNotCallType = nameof(HypernameNotCallType);
	private const string Indexes = nameof(Indexes);
	private const string IsAndExpr = nameof(IsAndExpr);
	private const string IsOrExpr = nameof(IsOrExpr);
	private const string IsXorExpr = nameof(IsXorExpr);
	private const string Lambda = nameof(Lambda);
	private const string LambdaExpr = nameof(LambdaExpr);
	private const string LambdaExpr4 = nameof(LambdaExpr4);
	private const string Members = nameof(Members);
	private const string MulDivExpr = nameof(MulDivExpr);
	private const string NoParameters = "no parameters";
	private const string OrExpr = nameof(OrExpr);
	private const string Parameters = nameof(Parameters);
	private const string Pattern = nameof(Pattern);
	private const string PMExpr = nameof(PMExpr);
	private const string PowExpr = nameof(PowExpr);
	private const string PrefixExpr = nameof(PrefixExpr);
	private const string Private = "private";
	private const string Protected = "protected";
	private const string QuestionExpr = nameof(QuestionExpr);
	private const string RangeExpr = nameof(RangeExpr);
	private const string Repeat = "repeat";
	private const string Switch = nameof(Switch);
	private const string TetraExpr = nameof(TetraExpr);
	private const string UnaryExpr4 = nameof(UnaryExpr4);
	private const string XorExpr = nameof(XorExpr);
	private int start, end;
	private String task = [];
	private TreeBranch? treeBranch;
	private object? extra;
	private BlockStack container = new();
	private bool success;
	private int blocksToJumpPos, registeredTypesPos, parameterListsPos;
	private readonly List<int> _PosStack = new(16, 0);
	private readonly List<int> _StartStack = new(16, 0);
	private readonly List<int> _EndStack = new(16, -1);
	private readonly List<String> _TaskStack = new(16, nameof(Main));
	private readonly List<List<String>> _ErLStack = new(16, [], Array.Empty<String>());
	private readonly List<TreeBranch?> _TBStack = new(16, null, null);
	private readonly List<object?> _ExtraStack = new(16) { null };
	private readonly List<BlockStack> _ContainerStack = new(16) { new() };
	private readonly BitList _SuccessStack = new(16) { false, false };
	private readonly List<int> _BTJPStack = new(16, 0), _RTPStack = new(16, 0), _PLPStack = new(16, 0);
	private int typeDepth;
	private readonly List<String> collectionTypes = new(16) { new() };
	private readonly List<ExtendedRestrictions> typeChainTemplate = new(16);
	private readonly List<int> tpos = new(16);
	private readonly BitList ioContexts = new(16) { true };
	private int globalUnnamedIndex = 1;
	private int _Stackpos;

	private static readonly Dictionary<String, (String Next, String TreeLabel, List<String> Operators)> operatorsMapping = new()
	{
		{ Members, (nameof(Member), Members, []) }, { "Expr", ("List", "Expr", []) }, { "List", (LambdaExpr, "List", []) },
		{ LambdaExpr, (AssignedExpr, "Expr", []) }, { Switch, (IsXorExpr, "Expr", []) },
		{ AssignedExpr, (QuestionExpr, "Expr", []) }, { QuestionExpr, (XorExpr, "Expr", []) },
		{ XorExpr, (OrExpr, "XorList", ["^^"]) }, { OrExpr, (AndExpr, "Expr", ["||"]) },
		{ AndExpr, (EquatedExpr, "Expr", ["&&"]) }, { EquatedExpr, (ComparedExpr, "Expr", []) },
		{ ComparedExpr, (BitwiseXorExpr, "Expr", [">", "<", ">=", "<="]) },
		{ IsXorExpr, (IsOrExpr, Pattern, ["xor"]) }, { IsOrExpr, (IsAndExpr, Pattern, ["or"]) },
		{ IsAndExpr, (nameof(IsUnaryExpr), Pattern, ["and"]) },
		{ BitwiseXorExpr, (BitwiseOrExpr, "Expr", ["^"]) }, { BitwiseOrExpr, (BitwiseAndExpr, "Expr", ["|"]) },
		{ BitwiseAndExpr, (BitwiseShiftExpr, "Expr", ["&"]) },
		{ BitwiseShiftExpr, (PMExpr, "Expr", [">>>", "<<<", ">>", "<<"]) },
		{ PMExpr, (MulDivExpr, "Expr", ["+", "-"]) }, { MulDivExpr, (PowExpr, "Expr", ["*", "/", "%"]) },
		{ PowExpr, (TetraExpr, "Expr", ["pow"]) }, { TetraExpr, (RangeExpr, "Expr", []) },
		{ RangeExpr, (nameof(UnaryExpr), "Expr", []) }, { PrefixExpr, ("PostfixExpr", "Expr", []) }
	};
	private static readonly G.Dictionary<String, dynamic> attributesMapping = new()
	{
		{ "ref", ParameterAttributes.Ref }, { "out", ParameterAttributes.Out },
		{ "params", ParameterAttributes.Params }, { Private, PropertyAttributes.Private },
		{ Protected, PropertyAttributes.Protected }, { "internal", PropertyAttributes.Internal },
		{ "public", PropertyAttributes.None }
	};
	private static readonly Dictionary<String, String> secondTasksMapping = new()
	{
		(Members, nameof(Members2)), ("Expr", nameof(Expr2)), ("List", nameof(List2)),
		(LambdaExpr, nameof(LambdaExpr2)), (Switch, nameof(Switch2)),
		(AssignedExpr, nameof(AssignedExpr2)), (QuestionExpr, nameof(QuestionExpr2)),
		(XorExpr, nameof(XorExpr2)), (OrExpr, "OrExpr2"), (AndExpr, "AndExpr2"),
		(IsXorExpr, "IsXorExpr2"), (IsOrExpr, "IsOrExpr2"), (IsAndExpr, "IsAndExpr2"),
		(EquatedExpr, nameof(EquatedExpr2)), (ComparedExpr, "ComparedExpr2"),
		(BitwiseXorExpr, "BitwiseXorExpr2"), (BitwiseOrExpr, "BitwiseOrExpr2"), (BitwiseAndExpr, "BitwiseAndExpr2"),
		(BitwiseShiftExpr, "BitwiseShiftExpr2"), (PMExpr, "PMExpr2"), (MulDivExpr, "MulDivExpr2"),
		(PowExpr, "PowExpr2"), (TetraExpr, "TetraExpr2"), (RangeExpr, nameof(RangeExpr2)), (PrefixExpr, nameof(PrefixExpr2))
	};
	private static readonly ImmutableArray<string> BasicExprKeywords = ["true", False, "this", NullString];
	private static readonly ImmutableArray<string> BasicExprKeywordsAndOperators = ["_",
		"true", False, "this", NullString, "Infty", "Uncty", "Pi", "E", "List"];
	private static readonly ImmutableArray<string> BasicExprOperators = ["Infty", "-Infty", "Uncty", "Pi", "E"];
	private static readonly ImmutableArray<string> MultiCharUnaryOperators = ["^", "sin", "cos", "tan", "asin", "acos", "atan"];
	private static readonly String OpeningRound = "(";
	private static readonly String OpeningSquare = "[";
	private static readonly String OpeningFigure = "{";
	private static readonly String ClosingRound = ")";
	private static readonly String ClosingSquare = "]";
	private static readonly String ClosingFigure = "}";

	public MainParsing(LexemStream lexemStream, int errorOccurred) : base(lexemStream)
	{
		this.errorOccurred = errorOccurred;
		_ErLStack[0] = errors ?? [];
		_EndStack[0] = lexems.Length;
	}

	internal (List<Lexem> Lexems, String String, TreeBranch TopBranch, List<String>? ErrorsList, int errorOccurred,
		BuiltInMemberCollections C) MainParse()
	{
		try
		{
			while (_Stackpos >= 0)
			{
				pos = _PosStack[_Stackpos];
				start = _StartStack[_Stackpos];
				end = _EndStack[_Stackpos];
				task = _TaskStack[_Stackpos];
				errors = _ErLStack[_Stackpos + 1];
				treeBranch = _TBStack[_Stackpos + 1];
				extra = _ExtraStack[_Stackpos];
				container = _ContainerStack[_Stackpos];
				success = _SuccessStack[_Stackpos + 1];
				blocksToJumpPos = _BTJPStack[_Stackpos];
				registeredTypesPos = _RTPStack[_Stackpos];
				parameterListsPos = _PLPStack[_Stackpos];
				if (errorOccurred == 2)
				{
					_SuccessStack[0] = true;
					break;
				}
				if (MainParseAction())
					continue;
				if (_Stackpos >= 1 && _SuccessStack[_Stackpos])
				{
					_PosStack[_Stackpos - 1] = pos;
					_BTJPStack[_Stackpos - 1] = blocksToJumpPos;
					_RTPStack[_Stackpos - 1] = registeredTypesPos;
					_PLPStack[_Stackpos - 1] = parameterListsPos;
				}
				_PosStack.RemoveAt(^1);
				_StartStack.RemoveAt(^1);
				_EndStack.RemoveAt(^1);
				_TaskStack.RemoveAt(^1);
				_ErLStack.RemoveAt(^1);
				_TBStack.RemoveAt(^1);
				_ExtraStack.RemoveAt(^1);
				_ContainerStack.RemoveAt(^1);
				_SuccessStack.RemoveAt(^1);
				_BTJPStack.RemoveAt(^1);
				_RTPStack.RemoveAt(^1);
				_PLPStack.RemoveAt(^1);
				_Stackpos--;
			}
			(_ErLStack[0] ??= []).AddRange(errors ?? []);
			if (_ErLStack[0].Any(x => x.StartsWith("Error")) && errorOccurred == 0)
				errorOccurred = 1;
			Debug.Assert(errorOccurred == 2
				|| collectionTypes.Length == 1 && typeChainTemplate.Length == 0 && tpos.Length == 0 && ioContexts.Length == 1);
			if (_SuccessStack[0])
				return (lexems, input, _TBStack[0] ?? new(nameof(Main), 0, []), _ErLStack[0], errorOccurred, C);
			else
			{
				(errors ??= []).Add(GetWreckPosPrefix(0xF001, ^1) + ": main parsing failed because of internal error");
				return RaiseWreck();
			}
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			var targetPos = _Stackpos >= 0 ? _PosStack[_Stackpos] : lexems.Length - 1;
			if (targetPos >= lexems.Length)
				targetPos--;
			var errorMessage = GetWreckPosPrefix(0xF000, targetPos)
				+ ": compilation failed because of internal compiler error\r\n";
			(errors ??= []).Add(errorMessage + @" (see %TEMP%\PL051.NStar.log for details)");
			File.WriteAllLines((Environment.GetEnvironmentVariable("TEMP") ?? throw new InvalidOperationException())
				+ @"\PL051.NStar.log", [errorMessage, "The internal exception was:", ex.GetType().Name,
					"The internal exception message was:", ex.Message,
					"The underlying internal exception was:", ex.InnerException?.GetType().Name ?? NullString,
					"The underlying internal exception message was:", ex.InnerException?.Message ?? NullString]);
			return RaiseWreck();
		}
	}

	private String GetWreckPosPrefix(ushort code, Index pos) =>
		"Technical wreck " + Convert.ToString(code, 16).ToUpper().PadLeft(4, '0')
		+ "in line " + lexems[pos].LineN.ToString() + " at position " + lexems[pos].Pos.ToString();

	private (List<Lexem> Lexems, String String, TreeBranch TopBranch,
		List<String>? ErrorsList, int errorOccurred, BuiltInMemberCollections C) RaiseWreck() => EmptySyntaxTree();

	private delegate bool ParseAction();

	private bool MainParseAction()
	{
		(String Next, String TreeLabel, List<String> Operators) taskWithoutIndex;
		var localTask = task.ToString();
#pragma warning disable IDE0079 // Удалить ненужное подавление
#pragma warning disable S1121
		return localTask switch
		{
			Parameters => IncreaseStack(nameof(Parameter), currentTask: "Parameters2",
				applyCurrentTask: true, currentExtra: new List<object>()),
			Members or "Expr" or "List" or LambdaExpr or Switch or AssignedExpr or QuestionExpr
				or XorExpr or OrExpr or AndExpr or IsXorExpr or IsOrExpr or IsAndExpr
				or EquatedExpr or ComparedExpr or BitwiseXorExpr or BitwiseOrExpr or BitwiseAndExpr
				or BitwiseShiftExpr or PMExpr or MulDivExpr or PowExpr or TetraExpr or RangeExpr or PrefixExpr =>
				IncreaseStack(operatorsMapping[task].Next, currentTask: secondTasksMapping[task],
				applyCurrentTask: true, currentBranch: new(operatorsMapping[task].TreeLabel, pos, pos + 1, container),
				assignCurrentBranch: true),
			"XorExpr2" => XorExpr2(),
			"OrExpr2" or "AndExpr2" or "IsXorExpr2" or "IsOrExpr2" or "IsAndExpr2" or "ComparedExpr2"
				or "BitwiseXorExpr2" or "BitwiseOrExpr2" or "BitwiseAndExpr2" or "BitwiseShiftExpr2"
				or "PMExpr2" or "MulDivExpr2" =>
				LeftAssociativeOperatorExpr2((taskWithoutIndex = operatorsMapping[task[..^1]]).Next,
				taskWithoutIndex.Operators),
			"PowExpr2" => RightAssociativeOperatorExpr2((taskWithoutIndex = operatorsMapping[task[..^1]]).Next,
				taskWithoutIndex.Operators),
			"PostfixExpr" => IncreaseStack(nameof(Hypername), currentTask: "PostfixExpr3", applyCurrentTask: true,
				currentBranch: new("Expr", pos, pos + 1, container), assignCurrentBranch: true),
			"PostfixExpr2" => PostfixExpr2_3(nameof(Type), "PostfixExpr3"),
			"PostfixExpr3" => PostfixExpr2_3(nameof(BasicExpr), "PostfixExpr4"),
			Indexes => IncreaseStack(LambdaExpr, currentTask: "Indexes2", applyCurrentTask: true,
				currentBranch: new(Indexes, pos, pos + 1, container), assignCurrentBranch: true),
			"HypernameConstType" or "HypernameNotCallConstType" => HypernameConstOrUsingType(DeclarationWay.Const),
			"HypernameUsingType" or "HypernameNotCallUsingType" => HypernameConstOrUsingType(DeclarationWay.Using),
			_ => MainParseDelegate(localTask)(),
		};
#pragma warning restore S1121
#pragma warning restore IDE0079 // Удалить ненужное подавление
	}

	private ParseAction MainParseDelegate(string task) => task switch
	{
		nameof(Main) => Main,
		nameof(Main2) => Main2,
		nameof(MainClosing) => MainClosing,
		nameof(Namespace) => Namespace,
		nameof(NamespaceClosing) => NamespaceClosing,
		nameof(Class) => Class,
		nameof(Class2) => Class2,
		nameof(ClassClosing) => ClassClosing,
		nameof(Record) => Record,
		nameof(Record2) => Record2,
		nameof(Enum) => Enum,
		nameof(Enum2) => Enum2,
		nameof(EnumClosing) => EnumClosing,
		nameof(Function) => Function,
		nameof(Function2) => Function2,
		nameof(Function3) => Function3,
		nameof(FunctionClosing) => FunctionClosing,
		nameof(ShortFunctionClosing) => ShortFunctionClosing,
		nameof(Constructor) => Constructor,
		nameof(Constructor2) => Constructor2,
		nameof(ConstructorClosing) => ConstructorClosing,
		"Parameters2" or "Parameters3" => Parameters2_3,
		nameof(Parameters4) => Parameters4,
		nameof(Parameter) => Parameter,
		nameof(Parameter2) => Parameter2,
		nameof(Parameter3) => Parameter3,
		nameof(ClassMain) => ClassMain,
		nameof(ClassMain2) => ClassMain2,
		nameof(ClassMain3) => ClassMain3,
		nameof(EnumMain) => EnumMain,
		nameof(EnumMain2) => EnumMain2,
		nameof(Members2) => Members2,
		nameof(Member) => Member,
		nameof(Member2) => Member2,
		nameof(Member3) => Member3,
		nameof(Member4) => Member4,
		nameof(Property) => Property,
		nameof(Property2) => Property2,
		nameof(PropertyGet) => PropertyGet,
		nameof(PropertySet) => PropertySet,
		nameof(PropertyClosing) => PropertyClosing,
		nameof(EnumConstant) => EnumConstant,
		nameof(EnumConstant2) => EnumConstant2,
		nameof(ActionChain) => ActionChain,
		nameof(ActionChain2) => ActionChain2,
		nameof(ActionChain3) => ActionChain3,
		nameof(Condition) => Condition,
		"Condition2" or "WhileRepeat2" or "For3" => Condition2_WhileRepeat2_For3,
		nameof(WhileRepeat) => WhileRepeat,
		nameof(For) => For,
		nameof(For2) => For2,
		nameof(SpecialAction) => SpecialAction,
		nameof(Return) => Return,
		nameof(Return2) => Return2,
		nameof(Try) => Try,
		nameof(Try2) => Try2,
		nameof(Try3) => Try3,
		nameof(Try4) => Try4,
		nameof(Catch) => Catch,
		nameof(Catch2) => Catch2,
		nameof(Catch3) => Catch3,
		nameof(Catch4) => Catch4,
		nameof(Expr2) => Expr2,
		nameof(List2) => List2,
		nameof(LambdaExpr2) => LambdaExpr2,
		"LambdaExpr3" or LambdaExpr4 => LambdaExpr3_4,
		nameof(LambdaExpr5) => LambdaExpr5,
		nameof(Switch2) => Switch2,
		"Switch3" or "Switch4" => Switch3_4,
		nameof(Switch5) => Switch5,
		nameof(AssignedExpr2) => AssignedExpr2,
		nameof(AssignedExpr3) => AssignedExpr3,
		nameof(DictionaryExpr) => DictionaryExpr,
		nameof(DictionaryExpr2) => DictionaryExpr2,
		nameof(DictionaryExpr3) => DictionaryExpr3,
		nameof(QuestionExpr2) => QuestionExpr2,
		nameof(QuestionExpr3) => QuestionExpr3,
		nameof(QuestionExpr4) => QuestionExpr4,
		nameof(EquatedExpr2) => EquatedExpr2,
		nameof(EquatedExpr3) => EquatedExpr3,
		"IsExprClosing" or "TetraExpr2" or UnaryExpr4 or "PostfixExpr4" => PassExpr,
		nameof(IsUnaryExpr) => IsUnaryExpr,
		nameof(IsExpr) => IsExpr,
		nameof(IsExpr2) => IsExpr2,
		nameof(RangeExpr2) => RangeExpr2,
		nameof(RangeExpr3) => RangeExpr3,
		nameof(UnaryExpr) => UnaryExpr,
		nameof(UnaryExpr2) => UnaryExpr2,
		nameof(UnaryExpr3) => UnaryExpr3,
		nameof(PrefixExpr2) => PrefixExpr2,
		nameof(Hypername) or HypernameNotCall => Hypername,
		nameof(HypernameNew) => HypernameNew,
		nameof(HypernameType) or HypernameNotCallType => HypernameType,
		nameof(HypernameBasicExpr) or "HypernameNotCallBasicExpr" => HypernameBasicExpr,
		nameof(HypernameCall) => HypernameCall,
		nameof(HypernameIndexes) or HypernameNotCallIndexes => HypernameIndexes,
		HypernameClosing or HypernameNotCallClosing or "BasicExpr4" => HypernameClosing_BasicExpr4,
		nameof(Indexes2) => Indexes2,
		nameof(Type) or nameof(TypeConstraints.BaseClassOrInterface) or nameof(TypeConstraints.BaseInterface)
			or nameof(TypeConstraints.NotAbstract) or nameof(TypeConstraints.EnumType)
			or nameof(TypeConstraints.Attribute) => Type,
		nameof(Attribute2) => Attribute2,
		nameof(IdentifierType2) => IdentifierType2,
		nameof(TypeListFail) => TypeListFail,
		nameof(TypeList) => TypeList,
		nameof(TypeList2) => TypeList2,
		nameof(TypeChain) => TypeChain,
		nameof(TypeChain2) => TypeChain2,
		nameof(TypeChainIteration) => TypeChainIteration,
		nameof(TypeChainIteration2) => TypeChainIteration2,
		nameof(TupleType) => TupleType,
		nameof(TupleType2) => TupleType2,
		nameof(TypeInt2) => TypeInt2,
		nameof(TypeClass) => TypeClass,
		nameof(BasicExpr) => BasicExpr,
		nameof(BasicExpr2) => BasicExpr2,
		nameof(BasicExpr3) => BasicExpr3,
		_ => Default,
	};

#pragma warning disable IDE0079 // Удалить ненужное подавление
#pragma warning disable S107
	private bool IncreaseStack(string newTask, string? currentTask = null, int pos_ = -1, bool applyPos = false,
		bool applyCurrentTask = false, int start_ = -1, int end_ = -1, List<String>? erl = null, bool applyCurrentErl = false,
		TreeBranch? currentBranch = null, bool addCurrentBranch = false, bool assignCurrentBranch = false,
		TreeBranch? newBranch = null, object? currentExtra = null, object? newExtra = null,
		BlockStack? container_ = null, int btjp = -1, int rtp = -1, int plp = -1) =>
		IncreaseStack(String.ReturnOrConstruct(newTask), String.ReturnOrConstruct(currentTask ?? ""),
			pos_, applyPos, applyCurrentTask, start_, end_, erl, applyCurrentErl, currentBranch, addCurrentBranch,
			assignCurrentBranch, newBranch, currentExtra, newExtra, container_, btjp, rtp, plp);

	private bool IncreaseStack(String newTask, String? currentTask = null, int pos_ = -1, bool applyPos = false,
		bool applyCurrentTask = false, int start_ = -1, int end_ = -1, List<String>? erl = null, bool applyCurrentErl = false,
		TreeBranch? currentBranch = null, bool addCurrentBranch = false, bool assignCurrentBranch = false,
		TreeBranch? newBranch = null, object? currentExtra = null, object? newExtra = null,
		BlockStack? container_ = null, int btjp = -1, int rtp = -1, int plp = -1)
	{
#pragma warning restore S107
#pragma warning restore IDE0079 // Удалить ненужное подавление
		static void CheckNoValue(ref int var, int defaultValue)
		{
			if (var == -1)
				var = defaultValue;
		}
		if (errorOccurred == 2)
			return false;
		erl ??= [];
		CheckNoValue(ref pos_, pos);
		CheckNoValue(ref start_, start);
		CheckNoValue(ref end_, end);
		currentBranch ??= treeBranch;
		container_ ??= container;
		CheckNoValue(ref btjp, blocksToJumpPos);
		CheckNoValue(ref rtp, registeredTypesPos);
		CheckNoValue(ref plp, parameterListsPos);
		if (applyPos)
			_PosStack[_Stackpos] = pos_;
		if (applyCurrentTask && currentTask is not null)
			_TaskStack[_Stackpos] = currentTask;
		if (applyCurrentErl)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		_ErLStack[_Stackpos + 1] = [];
		if (addCurrentBranch)
			_TBStack[_Stackpos]?.Add(currentBranch ?? TreeBranch.DoNotAdd());
		else if (assignCurrentBranch)
			_TBStack[_Stackpos] = currentBranch;
		_TBStack[_Stackpos + 1] = null;
		if (currentExtra is not null)
			_ExtraStack[_Stackpos] = currentExtra;
		_Stackpos++;
		_PosStack.Add(pos_);
		_StartStack.Add(pos_);
		_EndStack.Add(end_);
		_TaskStack.Add(newTask);
		_ErLStack.Add(erl);
		_TBStack.Add(newBranch);
		_ExtraStack.Add(newExtra);
		_ContainerStack.Add(container_.Value);
		_SuccessStack.Add(false);
		_BTJPStack.Add(btjp);
		_RTPStack.Add(rtp);
		_PLPStack.Add(plp);
		return true;
	}

	private bool Main()
	{
		SkipSemicolonsAndNewLines();
		if (pos >= end)
		{
			RemoveUnclosedTempTypes();
			return Default();
		}
		else if (IsCurrentLexemOther(ClosingFigure))
			return Default();
		else if (CheckBlockToJump(nameof(Namespace)))
			return IncreaseStack(nameof(Namespace), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
		else if (CheckBlockToJump(nameof(Class)))
			return IncreaseStack(nameof(Class), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
		else if (CheckBlockToJump(nameof(Record)))
			return IncreaseStack(nameof(Record), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
		else if (CheckBlockToJump(nameof(Enum)))
			return IncreaseStack(nameof(Enum), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
		else if (CheckBlockToJump(nameof(Function)))
			return IncreaseStack(nameof(Function), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
		else if (IsCurrentLexemOther(OpeningFigure))
			return IncreaseStack(nameof(Main), currentTask: nameof(MainClosing), pos_: pos + 1, applyPos: true,
				applyCurrentTask: true, container_: new(container.Append(new(BlockType.Unnamed,
				"#" + (container.Length == 0 ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++).ToString(), 1))));
		else
			return IncreaseStack(nameof(ActionChain), currentTask: nameof(Main2), applyPos: true, applyCurrentTask: true);
	}

	private bool Main2()
	{
		if (!success)
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			return Default();
		}
		_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Main));
		TransformErrorMessage();
		if (treeBranch is not null && !(treeBranch.Name.Length == 0 && treeBranch.Length == 0))
		{
			if (_TBStack[_Stackpos] is null)
			{
				if (treeBranch.Name == nameof(Main)
					&& !(pos < end && IsCurrentLexemOther(ClosingFigure)
					&& _Stackpos >= 1 && _TaskStack[_Stackpos - 1] != nameof(FunctionClosing)))
					_TBStack[_Stackpos] = new(nameof(Main), treeBranch.Elements);
				else
					_TBStack[_Stackpos] = new(nameof(Main), [treeBranch]);
			}
			else if (_TBStack[_Stackpos]!.Name == nameof(Main)
				&& treeBranch.Name.AsSpan() is nameof(Class) or nameof(BlockType.Struct) or nameof(BlockType.Interface)
				or nameof(Function) or nameof(Constructor) or ReturnString or Break)
				_TBStack[_Stackpos]?.Add(treeBranch);
			else if (treeBranch.Name == nameof(Main) && treeBranch.Length == 1
				&& treeBranch[0].Name.AsSpan() is WhileString or WhileNot && treeBranch[0].Length == 0)
				_TBStack[_Stackpos]?.Name = nameof(Main);
			else
			{
				_TBStack[_Stackpos]?.Name = nameof(Main);
				_TBStack[_Stackpos]?.AddRange(treeBranch.Elements);
			}
		}
		_TBStack[_Stackpos + 1] = null;
		return true;
	}

	private bool MainClosing()
	{
		SkipSemicolonsAndNewLines();
		if (!IsCurrentLexemOther(ClosingFigure))
			return EndWithError(0x2004, pos, false);
		RemoveUnclosedTempTypes();
		_PosStack[_Stackpos] = ++pos;
		_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Main));
		TransformErrorMessage();
		if (pos >= 2 && IsLexemOther(pos - 2, OpeningFigure) && IsLexemOther(pos - 1, ClosingFigure)
			&& _TBStack[_Stackpos] is null && treeBranch is null)
			_TBStack[_Stackpos] = new(nameof(Main), pos - 2, container);
		else if (_TBStack[_Stackpos] is null || _TBStack[_Stackpos]?.Length == 0 && (treeBranch is null
			|| treeBranch.Length <= 1 && treeBranch[0].Name == nameof(Main)))
			_TBStack[_Stackpos] = treeBranch;
		else
			AppendBranch(nameof(Main));
		if (_Stackpos != 0 && _TaskStack[_Stackpos - 1] == nameof(ActionChain2))
			return Default();
		_TBStack[_Stackpos + 1] = null;
		return true;
	}

	private void RemoveUnclosedTempTypes()
	{
		if (C.TempTypes.TryGetValue(container, out var containerTempTypes)
			&& C.Variables.TryGetValue(container, out var containerVariables))
		{
			containerTempTypes.BreakFilterInPlace(x => x.EndPos >= 0, out var wrongTempTypes);
			containerVariables.ExceptWith(wrongTempTypes.Convert(x => x.Name));
			C.Variables.ExceptWith(C.Variables.Filter(x => x.Value.Length == 0));
			containerTempTypes.FilterInPlace(x => x.EndPos >= 0);
			C.TempTypes.ExceptWith(C.TempTypes.Filter(x => x.Value.Length == 0));
		}
	}

	private bool Namespace()
	{
		if (CheckBlockToJump(nameof(Namespace)))
		{
			pos = blocksToJump[blocksToJumpPos].End;
			_TBStack[_Stackpos] = new("Namespace " + blocksToJump[blocksToJumpPos].Name, pos, pos + 1, container);
			return CheckOpeningBracketAndAddTask(nameof(Main), nameof(NamespaceClosing), BlockType.Namespace);
		}
		else
			return _SuccessStack[_Stackpos] = false;
	}

	private bool NamespaceClosing()
	{
		if (IsClosingFigureBracket())
			return EndWithAdding(true);
		else
		{
			var preservedPos = pos;
			CloseBracket(ref pos, ClosingFigure, ref errors, true, end);
			GenerateMessage(0x2004, preservedPos, true);
			return EndWithAdding(false);
		}
	}

	private bool Class()
	{
		if (!CheckBlockToJump(nameof(Class))
			|| !System.Enum.TryParse<BlockType>(blocksToJump[blocksToJumpPos].Type.AsSpan(), out var blockType))
			return _SuccessStack[_Stackpos] = false;
		_TBStack[_Stackpos] = new(blocksToJump[blocksToJumpPos].Type,
			new(blocksToJump[blocksToJumpPos].Name, pos, pos + 1, container));
		pos = blocksToJump[blocksToJumpPos].End;
		if (CheckClassSubordination())
			return CheckColonAndAddTask(blockType is BlockType.Struct or BlockType.Interface
				? nameof(TypeConstraints.BaseInterface) : nameof(TypeConstraints.BaseClassOrInterface),
				nameof(Class2), blockType);
		else
			return CheckOpeningBracketAndAddTask(nameof(ClassMain), nameof(ClassClosing), blockType);
	}

	private bool Class2()
	{
		CheckSuccess();
		TransformErrorMessage2();
		if (pos < end && IsCurrentLexemOperator(","))
		{
			if (!System.Enum.TryParse<BlockType>(blocksToJump[blocksToJumpPos].Type.AsSpan(), out var blockType))
				return _SuccessStack[_Stackpos] = false;
			return IncreaseStack(blockType is BlockType.Struct or BlockType.Interface
				? nameof(TypeConstraints.BaseInterface) : nameof(TypeConstraints.BaseClassOrInterface),
				currentTask: nameof(Class2), pos_: pos + 1, applyPos: true, applyCurrentTask: true,
				container_: new(container.ToList().Append(new(blockType, blocksToJump[blocksToJumpPos].Name, 1))));
		}
		pos = registeredTypes[registeredTypesPos].End;
		return CheckOpeningBracketAndAddTask(nameof(ClassMain), nameof(ClassClosing),
			System.Enum.Parse<BlockType>(blocksToJump[blocksToJumpPos].Type.AsSpan()),
			registeredTypes[registeredTypesPos++].Name);
		void CheckSuccess()
		{
			if (!(success && extra is NStarType NStarType && treeBranch is not null))
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				return;
			}
			if (blocksToJump[blocksToJumpPos].Type == nameof(BlockType.Struct) && NStarType.MainType.TryPeek(out var block)
				&& block.BlockType != BlockType.Interface)
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				GenerateMessage(0x2036, treeBranch.Pos, true);
				return;
			}
			var t = C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container, registeredTypes[registeredTypesPos].Name)];
			if (!t.BaseTypes[0].Equals(NullType) && NStarType.MainType.TryPeek(out block)
				&& block.BlockType != BlockType.Interface)
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				GenerateMessage(0x204A, treeBranch.Pos, true);
				return;
			}
			else if (NStarType.MainType.SkipLast(1).Equals(container)
				&& NStarType.MainType.TryPeek(out block) && block.Name == registeredTypes[registeredTypesPos].Name)
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				GenerateMessage(0x204C, treeBranch.Pos, true);
				return;
			}
			else if (C.GetBaseTypes(NStarType).Any(x => x.MainType.SkipLast(1).Equals(container)
				&& x.MainType.TryPeek(out block) && block.Name == registeredTypes[registeredTypesPos].Name))
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				GenerateMessage(0x204D, treeBranch.Pos, true);
				return;
			}
			else if (t.BaseTypes[0].Equals(NullType))
				t.BaseTypes[0] = NStarType;
			else if (t.BaseTypes.Contains(NStarType))
				GenerateMessage(0x8024, treeBranch.Pos, true);
			else
				t.BaseTypes.Add(NStarType);
			C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container, registeredTypes[registeredTypesPos].Name)] = t;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		}
	}

	private bool ClassClosing()
	{
		if (IsClosingFigureBracket())
			return EndWithAdding(true);
		else
		{
			var preservedPos = pos;
			CloseBracket(ref pos, ClosingFigure, ref errors, true, end);
			GenerateMessage(0x2004, preservedPos, true);
			return EndWithAdding(false);
		}
	}

	private bool Record()
	{
		if (!CheckBlockToJump(nameof(Record)))
			return _SuccessStack[_Stackpos] = false;
		_TBStack[_Stackpos] = new(nameof(Record), new(blocksToJump[blocksToJumpPos].Name, pos, pos + 1, container));
		pos = blocksToJump[blocksToJumpPos].End;
		if (CheckParameterList())
			return IncreaseStack(Parameters, currentTask: nameof(Record2), pos_: parameterLists[parameterListsPos].Start,
				applyCurrentTask: true, start_: parameterLists[parameterListsPos].Start,
				end_: parameterLists[parameterListsPos].End, currentExtra: new ExtendedMethodParameters(),
				plp: parameterListsPos + 1);
		else
		{
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Record2));
			_ExtraStack[_Stackpos] = new ExtendedMethodParameters();
			return true;
		}
	}

	private bool Record2()
	{
		if (!CheckBlockToJump2(nameof(Record)))
			return _SuccessStack[_Stackpos] = false;
		CheckSuccess();
		pos = blocksToJump[blocksToJumpPos++].End;
		if (!IsCurrentLexemTerminator())
			return _SuccessStack[_Stackpos] = false;
		return EndWithAdding(true);
		void CheckSuccess()
		{
			if (!success || extra is not ExtendedMethodParameters parameters)
				parameters = [];
			var blockToJumpContainer = blocksToJump[blocksToJumpPos].Container;
			var name = blocksToJump[blocksToJumpPos].Name;
			var t = C.UserDefinedTypes[(blockToJumpContainer, name)];
			if (parameters.Length == 0)
				_TBStack[_Stackpos]?.Add(new(NoParameters, blocksToJump[blocksToJumpPos].End - 1,
					blocksToJump[blocksToJumpPos].End, container));
			t.Decomposition = new(parameters.ToList(x => new G.KeyValuePair<String?, TreeBranch>(x.Name,
				new("type", blocksToJump[blocksToJumpPos].Start, blockToJumpContainer) { Extra = x.Type })));
			C.UserDefinedTypes[(blockToJumpContainer, name)] = t;
			BlockStack propertyContainer = new(blockToJumpContainer.Append(new(BlockType.Struct, name, 1)));
			if (!C.UserDefinedMethods.TryGetValue(propertyContainer, out var containerFunctions))
			{
				containerFunctions = [];
				C.UserDefinedMethods.Add(propertyContainer, containerFunctions);
			}
			containerFunctions.Add(nameof(Equals), [new(nameof(Equals), [], BoolType, FunctionAttributes.None,
				[new(ObjectType, "obj", ParameterAttributes.None, [])], [],
				new("type", 0, []) { Extra = new NStarType(container, NoBranches) })]);
			containerFunctions.Add(nameof(GetHashCode),
				[new(nameof(GetHashCode), [], IntType, FunctionAttributes.None, [], [],
				new("type", 0, []) { Extra = new NStarType(container, NoBranches) })]);
			if (!C.UserDefinedProperties.TryGetValue(propertyContainer, out var containerProperties))
			{
				containerProperties = [];
				C.UserDefinedProperties.Add(propertyContainer, containerProperties);
			}
			containerProperties.UnionWith(parameters.Convert(x => new G.KeyValuePair<String, UserDefinedProperty>(x.Name,
				new(x.Type, PropertyAttributes.NoSet | PropertyAttributes.Required, []))));
			if (!C.UserDefinedConstructors.TryGetValue(propertyContainer, out var containerConstructors))
			{
				containerConstructors = [];
				C.UserDefinedConstructors.Add(propertyContainer, containerConstructors);
			}
			containerConstructors.Add(new(ConstructorAttributes.AutoGenerated, parameters, [], [], null));
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			return;
		}
	}

	private bool Enum()
	{
		if (!CheckBlockToJump(nameof(Enum)))
			return _SuccessStack[_Stackpos] = false;
		pos = blocksToJump[blocksToJumpPos].End;
		if (CheckClassSubordination())
			return CheckColonAndAddTask(nameof(TypeConstraints.EnumType), nameof(Enum2), BlockType.Class);
		var t = C.UserDefinedTypes[(blocksToJump[blocksToJumpPos].Container, blocksToJump[blocksToJumpPos].Name)];
		_ExtraStack[_Stackpos] = t.BaseTypes[0] = IntType;
		C.UserDefinedTypes[(blocksToJump[blocksToJumpPos].Container, blocksToJump[blocksToJumpPos].Name)] = t;
		return CheckOpeningBracketAndAddTask(nameof(EnumMain), nameof(EnumClosing), BlockType.Class);
	}

	private bool Enum2()
	{
		CheckSuccess();
		TransformErrorMessage2();
		pos = registeredTypes[registeredTypesPos].End;
		return CheckOpeningBracketAndAddTask(nameof(EnumMain), nameof(EnumClosing), BlockType.Class,
			registeredTypes[registeredTypesPos++].Name);
		void CheckSuccess()
		{
			if (!(success && extra is NStarType NStarType && treeBranch is not null))
			{
				_TBStack[_Stackpos]?.Add(new TreeBranch("type", registeredTypes[registeredTypesPos].Start,
					registeredTypes[registeredTypesPos].End, container)
				{
					Extra = NullType
				});
				return;
			}
			var t = C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container,
				registeredTypes[registeredTypesPos].Name)];
			t.BaseTypes = NStarType;
			C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container, registeredTypes[registeredTypesPos].Name)] = t;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		}
	}

	private bool EnumClosing()
	{
		if (treeBranch is null || treeBranch.Length == 0)
		{
			GenerateMessage(0x2040, start, true);
			return EndWithEmpty();
		}
		if (IsClosingFigureBracket())
			return EndWithAdding(true);
		else
		{
			var preservedPos = pos;
			CloseBracket(ref pos, ClosingFigure, ref errors, true, end);
			GenerateMessage(0x2004, preservedPos, true);
			return EndWithAdding(false);
		}
	}

	private bool Function()
	{
		if (!CheckBlockToJump(nameof(Function)))
			return _SuccessStack[_Stackpos] = false;
		if (registeredTypesPos < registeredTypes.Length && blocksToJump[blocksToJumpPos].Start >= pos
			&& blocksToJump[blocksToJumpPos].End <= end)
			return IncreaseStack(nameof(Type), currentTask: nameof(Function2), pos_: registeredTypes[registeredTypesPos].Start,
				applyCurrentTask: true, start_: registeredTypes[registeredTypesPos].Start,
				end_: blocksToJump[blocksToJumpPos].End, currentExtra: new NStarType(new BlockStack(), NoBranches),
				rtp: registeredTypesPos + 1);
		else
		{
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Function2));
			return true;
		}
	}

	private bool Function2()
	{
		if (!CheckBlockToJump2(nameof(Function)))
			return _SuccessStack[_Stackpos] = false;
		var ioContext = false;
		CheckSuccess();
		TransformErrorMessage2();
		ioContexts.Add(ioContext);
		if (CheckParameterList())
		{
			return IncreaseStack(Parameters, currentTask: nameof(Function3), pos_: parameterLists[parameterListsPos].Start,
				applyCurrentTask: true, start_: parameterLists[parameterListsPos].Start,
				end_: parameterLists[parameterListsPos].End, currentExtra: new ExtendedMethodParameters(),
				plp: parameterListsPos + 1);
		}
		else
		{
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Function3));
			_ExtraStack[_Stackpos] = new ExtendedMethodParameters();
			return true;
		}
		void CheckSuccess()
		{
			if (success && extra is NStarType NStarType)
			{
				var container2 = blocksToJump[blocksToJumpPos].Container;
				var name = blocksToJump[blocksToJumpPos].Name;
				var localStart = blocksToJump[blocksToJumpPos].Start;
				var index = C.UserDefinedFunctionIndexes[container2][localStart];
				var t = C.UserDefinedMethods[container2][name][index];
				if ((t.Attributes & FunctionAttributes.IO) == FunctionAttributes.IO)
					ioContext = true;
				t.ReturnNStarType = NStarType;
				t.Location = _TBStack[_Stackpos]
					= new(nameof(Function), [new(name, localStart, blocksToJump[blocksToJumpPos].End, container),
					treeBranch ?? TreeBranch.DoNotAdd()]);
				C.UserDefinedMethods[container2][name][index] = t;
				return;
			}
			_TBStack[_Stackpos] = new(nameof(Function), [new(blocksToJump[blocksToJumpPos].Name,
				blocksToJump[blocksToJumpPos].Start, blocksToJump[blocksToJumpPos].End, container),
				new("type", blocksToJump[blocksToJumpPos].Start, blocksToJump[blocksToJumpPos].End, container)
				{
					Extra = NullType
				}]);
		}
	}

	private bool Function3()
	{
		if (!CheckBlockToJump2(nameof(Function)))
			return _SuccessStack[_Stackpos] = false;
		CheckSuccess();
		TransformErrorMessage2();
		pos = blocksToJump[blocksToJumpPos].End;
		if (success && (C.UserDefinedMethods[blocksToJump[blocksToJumpPos].Container]
			[blocksToJump[blocksToJumpPos].Name][0].Attributes & FunctionAttributes.New) == FunctionAttributes.Abstract)
		{
			ioContexts.RemoveAt(^1);
			SkipSemicolonsAndNewLines();
			blocksToJumpPos++;
			return EndWithAdding(true);
		}
		else if (IsCurrentLexemOperator("=>"))
		{
			pos++;
			if (pos < end)
				IsCurrentLexemTerminator();
			return IncreaseStack(LambdaExpr, currentTask: nameof(ShortFunctionClosing), applyPos: true,
				applyCurrentTask: true, applyCurrentErl: true, btjp: blocksToJumpPos + 1);
		}
		else
		{
			return CheckOpeningBracketAndAddTask(nameof(Main), nameof(FunctionClosing), BlockType.Function);
		}
		void CheckSuccess()
		{
			if (!success || extra is not ExtendedMethodParameters parameters)
			{
				_TBStack[_Stackpos]?.Add(new(NoParameters, blocksToJump[blocksToJumpPos].End - 1,
					blocksToJump[blocksToJumpPos].End, container));
				return;
			}
			var blockToJumpContainer = blocksToJump[blocksToJumpPos].Container;
			var name = blocksToJump[blocksToJumpPos].Name;
			var localStart = blocksToJump[blocksToJumpPos].Start;
			var index = C.UserDefinedFunctionIndexes[blockToJumpContainer][localStart];
			var t = C.UserDefinedMethods[blockToJumpContainer][name][index];
			if (C.UserDefinedMethods[blockToJumpContainer][name].Take(index)
				.Exists(x => x.Parameters.Length == parameters.Length
				&& x.Parameters.Combine(parameters).All(y => y.Item1.Type.Equals(y.Item2.Type)
				&& (y.Item1.Attributes & (ParameterAttributes.Ref | ParameterAttributes.Out)) == 0
				&& (y.Item2.Attributes & (ParameterAttributes.Ref | ParameterAttributes.Out)) == 0)))
			{
				GenerateMessage(0x2032, localStart, false, name, lexems[localStart].LineN, lexems[localStart].Pos);
				t.Attributes |= FunctionAttributes.Wrong;
				C.UserDefinedMethods[blockToJumpContainer][name][index] = t;
				return;
			}
			if (parameters.Length == 0)
			{
				_TBStack[_Stackpos]?.Add(new(NoParameters, blocksToJump[blocksToJumpPos].End - 1,
					blocksToJump[blocksToJumpPos].End, container));
				return;
			}
			t.Parameters = parameters;
			C.UserDefinedMethods[blockToJumpContainer][name][index] = t;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			return;
		}
	}

	private bool FunctionClosing()
	{
		ioContexts.RemoveAt(^1);
		if (!IsClosingFigureBracket())
			return EndWithError(0x2004, pos, false);
		var lineCount = lexems[pos - 1].LineN - lexems[_TBStack[_Stackpos]?.EndPos ?? pos - 1].LineN - 1;
		if (lineCount > CodeStyleRules.MaxLinesInFunction)
			GenerateMessage(0x8010, _TBStack[_Stackpos]?.Pos ?? 0, true, CodeStyleRules.MaxLinesInFunction, lineCount);
		return EndWithAdding(true);
	}

	private bool ShortFunctionClosing()
	{
		ioContexts.RemoveAt(^1);
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (treeBranch is null)
			return Default();
		var funcPos = lexems[_TBStack[_Stackpos]?.Pos ?? 0].LineN == lexems[treeBranch.Pos].LineN
			? _TBStack[_Stackpos]?.Pos ?? 0 : treeBranch.Pos;
		var expr = treeBranch.Name == "Expr" ? treeBranch : new("Expr", treeBranch);
		_TBStack[_Stackpos]?.Add(new(nameof(Main), new("return", expr) { Pos = funcPos }));
		return Default();
	}

	private bool Constructor()
	{
		if (CheckBlockToJump2(nameof(Constructor)))
		{
			_TBStack[_Stackpos] = new(nameof(Constructor), blocksToJump[blocksToJumpPos].Start,
				blocksToJump[blocksToJumpPos].End, container);
			TransformErrorMessage2();
			if (parameterListsPos < parameterLists.Length
				&& parameterLists[parameterListsPos].Start >= blocksToJump[blocksToJumpPos].Start
				&& parameterLists[parameterListsPos].End <= blocksToJump[blocksToJumpPos].End)
				return IncreaseStack(Parameters, currentTask: nameof(Constructor2),
					pos_: parameterLists[parameterListsPos].Start, applyCurrentTask: true,
					start_: parameterLists[parameterListsPos].Start, end_: parameterLists[parameterListsPos].End,
					currentExtra: new ExtendedMethodParameters(), plp: parameterListsPos + 1);
			else
			{
				_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Constructor2));
				_ExtraStack[_Stackpos] = new ExtendedMethodParameters();
				return true;
			}
		}
		else
			return _SuccessStack[_Stackpos] = false;
	}

	private bool Constructor2()
	{
		if (CheckBlockToJump2(nameof(Constructor)))
		{
			CheckSuccess();
			TransformErrorMessage2();
			pos = blocksToJump[blocksToJumpPos].End;
			return CheckOpeningBracketAndAddTask(nameof(Main), nameof(ConstructorClosing), BlockType.Constructor);
		}
		else
			return _SuccessStack[_Stackpos] = false;
		void CheckSuccess()
		{
			if (extra is not ExtendedMethodParameters parameters)
				parameters = [];
			var blockToJumpContainer = blocksToJump[blocksToJumpPos].Container;
			var index = C.UserDefinedConstructorIndexes[blockToJumpContainer][blocksToJump[blocksToJumpPos].Start];
			var t = C.UserDefinedConstructors[blockToJumpContainer][index];
			if (!success || treeBranch is null || parameters.Length == 0)
			{
				_TBStack[_Stackpos]?.Add(new(NoParameters, blocksToJump[blocksToJumpPos].End - 1,
					blocksToJump[blocksToJumpPos].End, container));
				if (parameters.Length == 0 && t.CustomAttributes.IndexOf(ImplicitConversionAttributeType) is var conversionIndex
					&& conversionIndex >= 0)
				{
					GenerateMessage(0x204F, treeBranch?.Pos ?? _TBStack[_Stackpos]?.Pos ?? 0, false);
					t.CustomAttributes.RemoveAt(conversionIndex);
				}
				return;
			}
			t.Parameters = parameters;
			C.UserDefinedConstructors[blockToJumpContainer][index] = t;
			_TBStack[_Stackpos]?.Add(treeBranch);
		}
	}

	private bool ConstructorClosing() => IsClosingFigureBracket() ? EndWithAdding(true) : EndWithError(0x2004, pos, false);

	private bool CheckBlockToJump(string string_) => CheckBlockToJump(String.ReturnOrConstruct(string_));

	private bool CheckBlockToJump(String string_) => CheckBlockToJump3() && blocksToJump[blocksToJumpPos].Start >= pos
		&& (lexems.GetSlice(pos..blocksToJump[blocksToJumpPos].Start)
		.All(x => x.Type == LexemType.Keyword || x.String.AsSpan() is "partial" or "record")
		|| string_.AsSpan() is not (nameof(Class) or nameof(BlockType.Struct) or nameof(BlockType.Interface)))
		&& !lexems.GetRange(pos, blocksToJump[blocksToJumpPos].Start - pos).ToHashSet().Convert(y => (y.Type, y.String))
		.Intersect([(LexemType.Other, ";"), (LexemType.Other, "\r\n"),
		(LexemType.Other, OpeningFigure), (LexemType.Other, ClosingFigure)]).Any()
		&& (blocksToJump[blocksToJumpPos].Type == string_
		|| string_ == nameof(Class)
		&& blocksToJump[blocksToJumpPos].Type.AsSpan() is nameof(BlockType.Struct) or nameof(BlockType.Interface));

	private bool CheckBlockToJump2(string string_) => CheckBlockToJump2(String.ReturnOrConstruct(string_));

	private bool CheckBlockToJump2(String string_) => CheckBlockToJump3() && blocksToJump[blocksToJumpPos].Type == string_;

	private bool CheckBlockToJump3() => blocksToJumpPos < blocksToJump.Length
		&& lexems[blocksToJump[blocksToJumpPos].Start].LineN == lexems[pos].LineN;

	private bool CheckClassSubordination() => registeredTypesPos < registeredTypes.Length
		&& lexems[registeredTypes[registeredTypesPos].Start].LineN == lexems[pos].LineN;

	private bool CheckParameterList() => parameterListsPos < parameterLists.Length
		&& parameterLists[parameterListsPos].Start >= blocksToJump[blocksToJumpPos].Start
		&& parameterLists[parameterListsPos].End <= blocksToJump[blocksToJumpPos].End;

	private bool IsClosingFigureBracket()
	{
		SkipSemicolonsAndNewLines();
		if (IsCurrentLexemOther(ClosingFigure))
		{
			pos++;
			return true;
		}
		return false;
	}

	private bool CheckColonAndAddTask(String newTask, String closingTask, BlockType blockType)
	{
		if (IsCurrentLexemOperator(":"))
			return IncreaseStack(newTask, currentTask: closingTask, pos_: pos + 1, applyPos: true, applyCurrentTask: true,
				container_: new(container.ToList().Append(new(blockType, blocksToJump[blocksToJumpPos].Name, 1))));
		else
			return EndWithError(0x2006, pos, false);
	}

	private bool CheckOpeningBracketAndAddTask(String newTask, String closingString, BlockType blockType, String? name = null)
	{
		BlockStack newContainer = new(container.ToList().Append(new(blockType, name ?? blocksToJump[blocksToJumpPos].Name, 1)));
		if (IsCurrentLexemOther(OpeningFigure))
			return IncreaseStack(newTask, currentTask: closingString, pos_: pos + 1, applyPos: true, applyCurrentTask: true,
				container_: newContainer, btjp: blocksToJumpPos + 1);
		else if (pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure))
			return IncreaseStack(newTask, currentTask: closingString, pos_: pos + 2, applyPos: true, applyCurrentTask: true,
				container_: newContainer, btjp: blocksToJumpPos + 1);
		ioContexts.RemoveAt(^1);
		return EndWithError(0x2003, pos, false);
	}

	private bool Parameters2_3()
	{
		if (pos >= end)
			return ParametersEnd();
		else if (IsCurrentLexemOperator(","))
		{
			TransformErrorMessageAndAppendBranch(Parameters);
			_TBStack[_Stackpos + 1] = null;
			AddParameter();
			return IncreaseStack(nameof(Parameter), pos_: pos + 1, applyPos: true, currentExtra: new List<object>());
		}
		else
			return EndWithError(0x2019, pos, false);
	}

	private bool Parameters4()
	{
		if (pos >= end)
			return ParametersEnd();
		else if (IsCurrentLexemOperator(","))
			return EndWithError(0x201A, pos, false);
		else
			return EndWithError(0x2019, pos, false);
	}

	private bool ParametersEnd()
	{
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		AppendBranch(Parameters);
		AddParameter();
		return Default();
	}

	private void AddParameter()
	{
		if (_ExtraStack[_Stackpos - 1] is not ExtendedMethodParameters parameters)
			return;
		if (extra is not ExtendedMethodParameter parameter)
			parameter = new();
		if (parameters.Length >= MaxFunctionParameters)
		{
			GenerateMessage(0x9022, pos, false, MaxFunctionParameters);
			return;
		}
		parameters?.Add(parameter);
		_ExtraStack[_Stackpos - 1] = parameters;
	}

	private bool Parameter()
	{
		if (IsParameterModifier())
		{
			if (lexems[pos].String == "params")
				_TaskStack[_Stackpos - 1] = nameof(Parameters4);
			AddPropertyAttribute(attributesMapping[lexems[pos].String], nameof(Parameter));
		}
		else
			AddPropertyAttribute(ParameterAttributes.None, nameof(Parameter), false);
		while (IsParameterModifier())
		{
			pos++;
			GenerateMessage(0x2020, pos - 1, false);
		}
		return IncreaseStack(nameof(Type), currentTask: nameof(Parameter2), pos_: pos, applyPos: true, applyCurrentTask: true,
			currentExtra: new NStarType(new BlockStack(), NoBranches));
	}

	private bool Parameter2()
	{
		if (_ExtraStack[_Stackpos - 1] is not List<object> paramCollection)
			return _SuccessStack[_Stackpos] = false;
		if (_TBStack[_Stackpos] is not null
			&& paramCollection[0] is ParameterAttributes attributes)
			_TBStack[_Stackpos]!.Extra = attributes;
		if (extra is NStarType NStarType)
			ValidateLocalName(NStarType);
		if (!AddExtraAndIdentifier())
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			_TBStack[_Stackpos]?.Add(new([], pos, pos + 1, container));
			CheckParameters3(true, true);
			return Default();
		}
		if (IsCurrentLexemOperator("="))
		{
			if (_TaskStack[_Stackpos - 1] != nameof(Parameters4))
				_TaskStack[_Stackpos - 1] = "Parameters3";
			if (paramCollection[0] is ParameterAttributes parameterAttributes)
			{
				paramCollection[0] = parameterAttributes | ParameterAttributes.Optional;
				paramCollection.Add(pos + 1);
				_ExtraStack[_Stackpos - 1] = paramCollection;
			}
			return IncreaseStack("Expr", currentTask: nameof(Parameter3), pos_: pos + 1, applyPos: true, applyCurrentTask: true,
				applyCurrentErl: true, currentBranch: new("optional", pos, pos + 1, container), addCurrentBranch: true);
		}
		else
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			CheckParameters3();
			return Default();
		}
	}

	private bool Parameter3()
	{
		if (success)
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		else
			_TBStack[_Stackpos]?.Add(new(NullString, pos, pos + 1, container));
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection)
		{
			var NStarType = (NStarType)paramCollection[1];
			_ExtraStack[_Stackpos - 1] = new ExtendedMethodParameter(NStarType, (String)paramCollection[2],
				(ParameterAttributes)paramCollection[0], NullString);
			if (!C.Variables.TryGetValue(container, out var containerVariables))
			{
				containerVariables = [];
				C.Variables.Add(container, containerVariables);
			}
			containerVariables.Add((String)paramCollection[2], (NStarType, false));
		}
		return Default();
	}

	private bool IsParameterModifier() => IsLexemKeyword(pos, ["ref", "out", "params"]);

	private void CheckParameters3(bool expectIdentifier = false, bool skipParameterName = false)
	{
		if (_TaskStack[_Stackpos - 1] == "Parameters3")
		{
			GenerateMessage(0x201B, pos, false, expectIdentifier);
			_TBStack[_Stackpos]?.Add(new(NullString, pos, pos + 1, container));
		}
		else
			_TBStack[_Stackpos]?.Add(new("no optional", pos, pos + 1, container));
		if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection)
		{
			var NStarType = (NStarType)paramCollection[1];
			_ExtraStack[_Stackpos - 1] = new ExtendedMethodParameter(NStarType,
				skipParameterName ? [] : (String)paramCollection[2],
				(ParameterAttributes)paramCollection[0], _TBStack[_Stackpos]?[^1].Name ?? "no optional");
		}
	}

	private bool ClassMain()
	{
		SkipSemicolonsAndNewLines();
		return IncreaseStack(nameof(Class), currentTask: nameof(ClassMain2), pos_: pos, applyPos: true, applyCurrentTask: true,
			currentBranch: new(nameof(ClassMain), pos, pos + 1, container), assignCurrentBranch: true);
	}

	private bool ClassMain2()
	{
		SkipSemicolonsAndNewLines();
		if (success)
			return IncreaseStack(nameof(Class), pos_: pos, applyPos: true, applyCurrentErl: true, addCurrentBranch: true);
		return IncreaseStack(Members, currentTask: nameof(ClassMain3), pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool ClassMain3()
	{
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (success && treeBranch is not null && treeBranch.Length != 0)
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		return Default();
	}

	private bool EnumMain()
	{
		SkipSemicolonsAndNewLines();
		return IncreaseStack(nameof(EnumConstant), currentTask: nameof(EnumMain2), pos_: pos, applyPos: true,
			applyCurrentTask: true, currentBranch: new(nameof(ClassMain), pos, pos + 1, container),
			currentExtra: new List<object>(), assignCurrentBranch: true);
	}

	private bool EnumMain2()
	{
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		SkipSemicolonsAndNewLines();
		if (!success || treeBranch is null)
			return Default();
		_TBStack[_Stackpos]?.Add(treeBranch);
		return IncreaseStack(nameof(EnumConstant), currentTask: nameof(EnumMain2),
			applyCurrentTask: true, currentExtra: new List<object>());
	}

	private bool Members2()
	{
		if (success)
		{
			SkipSemicolonsAndNewLines();
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			return IncreaseStack(nameof(Member), pos_: pos, applyPos: true, currentBranch: treeBranch, addCurrentBranch: true);
		}
		else
		{
			PropertiesAction();
			return Default();
		}
	}

	private void PropertiesAction()
	{
		if (!C.UserDefinedConstructors.TryGetValue(container, out var containerConstructors))
		{
			containerConstructors = [];
			C.UserDefinedConstructors.Add(container, containerConstructors);
		}
		var increment = 0;
		if (!containerConstructors.Exists(x => x.Parameters.Length == 0))
		{
			containerConstructors.Insert(0,
				new ConstructorOverload(ConstructorAttributes.Multiconst | ConstructorAttributes.AutoGenerated,
				[], [-1], [], null));
			increment++;
		}
		ExtendedMethodParameters parameters = [];
		if (C.UserDefinedTypes.TryGetValue(SplitType(container), out var userDefinedType)
			&& CreateVar(C.GetAllProperties(userDefinedType.BaseTypes[0].MainType), out var baseProperties).Length != 0)
			foreach (var property in baseProperties.Convert(x => x.Value))
			{
				if (property.Attributes is not (PropertyAttributes.None or PropertyAttributes.Internal))
					continue;
				parameters.Add(new(property.NStarType,
					new(RandomVarName()), ParameterAttributes.Optional, NullString));
			}
		if (C.UserDefinedProperties.TryGetValue(container, out var properties)
			&& properties.Length != 0
			&& C.UserDefinedPropertiesOrder.TryGetValue(container, out var propertiesOrder)
			&& propertiesOrder.Length != 0)
		{
			foreach (var propertyName in propertiesOrder)
			{
				if (!properties.TryGetValue(propertyName, out var property)
					|| (property.Attributes & PropertyAttributes.ExplicitAccess) != 0)
					continue;
				parameters.Add(new(property.NStarType, propertyName, ParameterAttributes.Optional, NullString));
			}
		}
		if (!containerConstructors.Exists(x => x.Parameters.Length == parameters.Length
			&& x.Parameters.Combine(parameters).All(x => x.Item1.Type.Equals(x.Item2.Type))))
		{
			containerConstructors.Insert(increment++,
				new ConstructorOverload(ConstructorAttributes.Multiconst | ConstructorAttributes.AutoGenerated,
				parameters, [-1], [], null));
		}
		if (C.UserDefinedConstructorIndexes.TryGetValue(container, out var containerConstructorIndexes))
		{
			for (var i = 0; i < containerConstructorIndexes.Length; i++)
				containerConstructorIndexes[containerConstructorIndexes.Keys[i]] += increment;
		}
	}

	private bool Member()
	{
		if (pos + 1 < end && IsCurrentLexemOther("[") && lexems[pos + 1].Type == LexemType.Identifier
			&& IsValidAttribute(lexems[pos + 1].String))
			return IncreaseStack(nameof(TypeConstraints.Attribute), currentTask: nameof(Attribute2),
				pos_: pos + 1, applyPos: true, applyCurrentTask: true,
				currentExtra: new NStarType(new BlockStack(), NoBranches));
		return IncreaseStack(nameof(Property), currentTask: nameof(Member2), applyCurrentTask: true,
			currentExtra: new List<object>());
	}

	private bool Member2()
	{
		if (success)
			return EndWithAssigning(true);
		else
			return IncreaseStack(nameof(Function), currentTask: nameof(Member3), applyCurrentTask: true,
				currentExtra: new List<object>());
	}

	private bool Member3() => success ? EndWithAssigning(true) : IncreaseStack(nameof(Constructor),
		currentTask: nameof(Member4), applyCurrentTask: true);

	private bool Member4()
	{
		if (success)
			return EndWithAssigning(true);
		else
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			return _SuccessStack[_Stackpos] = false;
		}
	}

	private bool Attribute2()
	{
		if (!success || extra is not NStarType NStarType)
			return IncreaseStack(nameof(Property), currentTask: nameof(Member2), applyCurrentTask: true,
				currentExtra: new List<object>());
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemOther(']'))
		{
			_PosStack[_Stackpos] = ++pos;
			return IncreaseStack(nameof(Property), currentTask: nameof(Member2), applyCurrentTask: true,
				currentExtra: new List<object>());
		}
		else if (!IsCurrentLexemOperator(","))
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		pos++;
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		if (!(lexems[pos].Type == LexemType.Identifier && IsValidAttribute(lexems[pos].String)))
		{
			GenerateMessage(0x204E, pos, false);
			CloseBracket(ref pos, ClosingSquare, ref errors, false);
			return Default();
		}
		return IncreaseStack(nameof(TypeConstraints.Attribute), currentTask: nameof(Attribute2),
			pos_: pos, applyPos: true, applyCurrentTask: true, currentExtra: new NStarType(new BlockStack(), NoBranches));
	}

	bool IsValidAttribute(String s, bool notAbstract = true)
	{
		if (!s.EndsWith(nameof(Attribute)))
			s = s.Concat(nameof(Attribute));
		if (ExtraTypes.TryGetValue(([], s), out var netType) && !(netType.IsAbstract && notAbstract)
			&& typeof(Attribute).IsAssignableFrom(netType))
			return true;
		if (ioContexts[^1] && ImportedTypes.TryGetValue(([], s), out netType) && !(netType.IsAbstract && notAbstract)
			&& typeof(Attribute).IsAssignableFrom(netType))
			return true;
		if (ioContexts[^1] && IOTypes.TryGetValue(([], s), out netType) && !(netType.IsAbstract && notAbstract)
			&& typeof(Attribute).IsAssignableFrom(netType))
			return true;
		if (C.UserDefinedTypes.TryGetValue(([], s), out var userDefinedType)
			&& (userDefinedType.Attributes & TypeAttributes.Delegate) is 0 or TypeAttributes.Sealed
			&& C.IsEqualOrDerived(userDefinedType.BaseTypes[0], AttributeType))
			return true;
		foreach (var x in C.ExplicitlyConnectedNamespaces)
		{
			if (ExtraTypes.TryGetValue((x, s), out netType) && !(netType.IsAbstract && notAbstract)
				&& typeof(Attribute).IsAssignableFrom(netType))
				return true;
			if (ioContexts[^1] && ImportedTypes.TryGetValue((x, s), out netType) && !(netType.IsAbstract && notAbstract)
				&& typeof(Attribute).IsAssignableFrom(netType))
				return true;
			if (ioContexts[^1] && IOTypes.TryGetValue((x, s), out netType) && !(netType.IsAbstract && notAbstract)
				&& typeof(Attribute).IsAssignableFrom(netType))
				return true;
			if (C.UserDefinedTypes.TryGetValue((GetNamespaceStack(x), s), out userDefinedType)
				&& (userDefinedType.Attributes & TypeAttributes.Delegate) is 0 or TypeAttributes.Sealed
				&& C.IsEqualOrDerived(userDefinedType.BaseTypes[0], AttributeType))
				return true;
		}
		return false;
	}

	private bool Property()
	{
		var oldPos = pos;
		if (IsLexemKeyword(pos, [Private, Protected, "internal", "public"]))
		{
			AddPropertyAttribute(attributesMapping[lexems[pos].String], nameof(Property));
			if (lexems[pos].String == "public")
				GenerateMessage(0x202F, pos - 1, false);
		}
		else
			AddPropertyAttribute(PropertyAttributes.None, nameof(Property), false);
		var mask = (IsCurrentLexemKeyword("static") ? 2 : 0)
			+ ((C.UserDefinedTypes[SplitType(container)].Attributes & TypeAttributes.Delegate) == TypeAttributes.Static ? 1 : 0);
		if (mask == 3)
			GenerateMessage(0x8000, pos, false);
		if (mask >= 1)
			AddPropertyAttribute2(PropertyAttributes.Static);
		if (mask >= 2)
			pos++;
		if (IsCurrentLexemKeyword("const"))
		{
			if (mask >= 2)
				GenerateMessage(0x800B, pos - 1, false);
			_TBStack[_Stackpos]?.Name = "Constant";
			AddPropertyAttribute2(PropertyAttributes.Static | PropertyAttributes.Const);
			pos++;
		}
		else
		{
			if (IsCurrentLexemKeyword("new"))
			{
				AddPropertyAttribute2(PropertyAttributes.New);
				pos++;
			}
			if (IsCurrentLexemKeyword(Abstract))
			{
				AddPropertyAttribute2(PropertyAttributes.Abstract);
				pos++;
			}
			else if (IsCurrentLexemKeyword(Sealed))
			{
				AddPropertyAttribute2(PropertyAttributes.Sealed);
				pos++;
			}
			else if (pos < end && lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "required")
			{
				if (mask >= 2)
					GenerateMessage(0x2035, pos - 1, false);
				else
					AddPropertyAttribute2(PropertyAttributes.Required);
				pos++;
			}
		}
		if (IsCurrentLexemKeyword(nameof(Constructor)))
		{
			pos = _PosStack[_Stackpos] = oldPos;
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Constructor));
			_TaskStack[_Stackpos - 1] = nameof(Member4);
			_ExtraStack[_Stackpos - 1] = null;
			return true;
		}
		return IncreaseStack(nameof(Type), currentTask: nameof(Property2), pos_: pos, applyPos: true, applyCurrentTask: true,
			currentExtra: new NStarType(new BlockStack(), NoBranches));
	}

	private bool Property2()
	{
		if (_ExtraStack[_Stackpos - 1] is not List<object> paramCollection || IsCurrentLexemKeyword(nameof(Function)))
			return _SuccessStack[_Stackpos] = false;
		if (extra is NStarType NStarType)
		{
			if (NStarType.MainType.Equals(RecursiveBlockStack))
				ValidateTypeName();
			else if (((PropertyAttributes)paramCollection[0] & (PropertyAttributes.Private | PropertyAttributes.Protected)) == 0
				|| ((PropertyAttributes)paramCollection[0] & PropertyAttributes.Const) == PropertyAttributes.Const)
				ValidateOpenName();
			else
				ValidateLocalName(NStarType);
		}
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (!AddExtraAndIdentifier())
			return EndWithError(0x2001, pos, false);
		if ((IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)) && GetSet() is bool getSet)
			return getSet;
		if (IsCurrentLexemOperator("="))
		{
			if (!ValidateAbstract())
				return false;
			return IncreaseStack("Expr", currentTask: nameof(PropertyClosing),
				pos_: pos + 1, applyPos: true, applyCurrentTask: true);
		}
		else
		{
			if (((PropertyAttributes)paramCollection[0] & PropertyAttributes.Const) == PropertyAttributes.Const)
			{
				GenerateMessage(0x203D, pos, false);
				while (!IsCurrentLexemTerminator())
					pos++;
				return EndWithEmpty();
			}
			if (!IsCurrentLexemTerminator())
				return EndWithError(0x2002, pos, false);
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			_TBStack[_Stackpos]?.Add(new(NullString, pos - 1, container));
			return AddUserDefinedProperty();
		}
		bool? GetSet()
		{
			pos++;
			if (IsCurrentLexemOther(OpeningFigure))
				pos++;
			if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection
				&& ((PropertyAttributes)paramCollection[0] & PropertyAttributes.Const) == PropertyAttributes.Const)
			{
				GenerateMessage(0x203C, pos - 1, false);
				CloseBracket(ref pos, ClosingFigure, ref errors, false);
				while (!IsCurrentLexemTerminator())
					pos++;
				return EndWithEmpty();
			}
			IsCurrentLexemTerminator();
			if (!CheckIdentifier("get"))
				return false;
			if (IsCurrentLexemOperator("=>"))
			{
				if (!ValidateAbstract())
					return false;
				return IncreaseStack(LambdaExpr, currentTask: nameof(PropertyGet), pos_: pos + 1, applyPos: true,
					applyCurrentTask: true, applyCurrentErl: true);
			}
			else if (IsCurrentLexemOperator(","))
				pos++;
			else
			{
				AddPropertyAttribute2(PropertyAttributes.NoSet);
				if (ValidateLexemOrEndWithError(ClosingFigure))
					return null;
				CloseBracket(ref pos, ClosingFigure, ref errors, false);
				while (!IsCurrentLexemTerminator())
					pos++;
				return EndWithEmpty();
			}
			if (IsLexemKeyword(pos, [Private, Protected]))
			{
				AddPropertyAttribute2(lexems[pos].String == Private ? PropertyAttributes.PrivateSet
					: PropertyAttributes.ProtectedSet);
				pos++;
			}
			if (pos >= end || lexems[pos].Type != LexemType.Identifier || lexems[pos].String != "init")
			{
				if (!CheckIdentifier("set"))
					return false;
				if (IsCurrentLexemOperator("=>"))
				{
					_TBStack[_Stackpos] = null;
					return EndWithError(0x2045, pos, true);
				}
				IsCurrentLexemTerminator();
				return ValidateLexemOrEndWithError(ClosingFigure) ? null : false;
			}
			AddPropertyAttribute2(PropertyAttributes.SetOnce);
			pos++;
			SkipSemicolonsAndNewLines();
			if (ValidateLexemOrEndWithError(ClosingFigure))
				return null;
			CloseBracket(ref pos, ClosingFigure, ref errors, false);
			while (!IsCurrentLexemTerminator())
				pos++;
			return EndWithEmpty();
		}
		bool CheckIdentifier(String string_)
		{
			if (pos < end && lexems[pos].Type == LexemType.Identifier && lexems[pos].String == string_)
			{
				pos++;
				return true;
			}
			else
				return EndWithError(0x2008, pos, false, "\"" + string_ + "\"");
		}
		bool ValidateAbstract()
		{
			if (((PropertyAttributes)paramCollection[0] & PropertyAttributes.Abstract) == PropertyAttributes.Abstract)
			{
				GenerateMessage(0x2049, pos, false);
				while (!IsCurrentLexemTerminator())
					pos++;
				return EndWithEmpty();
			}
			return true;
		}
	}

	private bool PropertyGet()
	{
		if (!success || _ExtraStack[_Stackpos - 1] is not List<object> paramCollection)
			return _SuccessStack[_Stackpos] = false;
		AddPropertyAttribute2(PropertyAttributes.ExplicitAccess);
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (treeBranch is null)
			return _SuccessStack[_Stackpos] = false;
		if (((PropertyAttributes)paramCollection[0] & PropertyAttributes.Const) == PropertyAttributes.Const)
		{
			_TBStack[_Stackpos] = null;
			return EndWithError(0x2046, pos, true);
		}
		_TBStack[_Stackpos]?.Add(new("GetSet", treeBranch));
		if (!IsCurrentLexemOperator(","))
		{
			AddPropertyAttribute2(PropertyAttributes.NoSet);
			IsCurrentLexemTerminator();
			if (ValidateLexemOrEndWithError(ClosingFigure))
				return AddUserDefinedProperty();
			CloseBracket(ref pos, ClosingFigure, ref errors, false);
			if (IsCurrentLexemOperator("="))
				GenerateMessage(0x2047, pos++, false);
			while (!IsCurrentLexemTerminator())
				pos++;
			return EndWithEmpty();
		}
		pos++;
		IsCurrentLexemTerminator();
		if (IsLexemKeyword(pos, [Private, Protected]))
		{
			AddPropertyAttribute2(lexems[pos].String == Private ? PropertyAttributes.PrivateSet
				: PropertyAttributes.ProtectedSet);
			pos++;
		}
		if (pos >= end || lexems[pos].Type != LexemType.Identifier || lexems[pos].String != "init")
		{
			if (pos >= end || lexems[pos].Type != LexemType.Identifier || lexems[pos].String != "set")
				return false;
			pos++;
			if (!IsCurrentLexemOperator("=>"))
			{
				_TBStack[_Stackpos] = null;
				return EndWithError(0x2045, pos, true);
			}
			if (((PropertyAttributes)paramCollection[0] & PropertyAttributes.Abstract) == PropertyAttributes.Abstract)
			{
				GenerateMessage(0x2049, pos, false);
				while (!IsCurrentLexemTerminator())
					pos++;
				return EndWithEmpty();
			}
			return IncreaseStack(LambdaExpr, currentTask: nameof(PropertySet), pos_: pos + 1, applyPos: true,
				applyCurrentTask: true, applyCurrentErl: true);
		}
		AddPropertyAttribute2(PropertyAttributes.SetOnce);
		pos++;
		SkipSemicolonsAndNewLines();
		if (!IsCurrentLexemOperator("=>"))
		{
			_TBStack[_Stackpos] = null;
			return EndWithError(0x2045, pos, true);
		}
		return IncreaseStack(LambdaExpr, currentTask: nameof(PropertySet), pos_: pos + 1, applyPos: true,
			applyCurrentTask: true, applyCurrentErl: true, btjp: blocksToJumpPos + 1);
	}

	private bool PropertySet()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (treeBranch is null)
			return Default();
		_TBStack[_Stackpos]?[^1].Add(treeBranch);
		IsCurrentLexemTerminator();
		if (ValidateLexemOrEndWithError(ClosingFigure))
			return AddUserDefinedProperty();
		if (IsCurrentLexemOperator("="))
			GenerateMessage(0x2047, pos++, false);
		CloseBracket(ref pos, ClosingFigure, ref errors, false);
		while (!IsCurrentLexemTerminator())
			pos++;
		return EndWithEmpty();
	}

	private bool PropertyClosing()
	{
		if (!success || _ExtraStack[_Stackpos - 1] is not List<object> paramCollection)
			return _SuccessStack[_Stackpos] = false;
		if (!IsCurrentLexemTerminator())
			return EndWithError(0x2002, pos, false);
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		if (((PropertyAttributes)paramCollection[0] & PropertyAttributes.Const) == PropertyAttributes.Const)
			return AddUserDefinedConstant();
		return AddUserDefinedProperty();
	}

	private bool EnumConstant()
	{
		if (_ExtraStack[_Stackpos - 2] is not NStarType NStarType
			|| pos >= end || lexems[pos].Type != LexemType.Identifier)
			return _SuccessStack[_Stackpos] = false;
		_TBStack[_Stackpos] = new("Constant", [new("type", pos, pos + 1, container) { Extra = NStarType },
			new(lexems[pos].String, pos, pos + 1, container)]);
		if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection)
			paramCollection.Add(PropertyAttributes.Const).Add(NStarType).Add(lexems[pos].String);
		pos++;
		if (!IsCurrentLexemOperator("="))
		{
			GenerateMessage(0x203D, pos, false);
			while (!IsCurrentLexemTerminator())
				pos++;
			return EndWithEmpty();
		}
		return IncreaseStack("Expr", currentTask: nameof(EnumConstant2), pos_: pos + 1, applyPos: true, applyCurrentTask: true);
	}

	private bool EnumConstant2()
	{
		if (!success || _ExtraStack[_Stackpos - 1] is not List<object>)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || !IsCurrentLexemOperator(","))
			return EndWithError(0x2008, pos, false, "comma");
		pos++;
		if (!IsCurrentLexemTerminator())
			return EndWithError(0x2002, pos, false);
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		return AddUserDefinedConstant();
	}

	private void AddPropertyAttribute(dynamic atrribute, String treeString, bool increasePos = true)
	{
		if (increasePos)
			pos++;
		_TBStack[_Stackpos] = new(treeString, pos, container);
		_ExtraStack[_Stackpos - 1] = (_ExtraStack[_Stackpos - 1] as List<object> ?? []).Append((object)atrribute);
	}

	private void AddPropertyAttribute2(PropertyAttributes attribute)
	{
		if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection)
		{
			paramCollection[0] = (PropertyAttributes)paramCollection[0] | attribute;
			_ExtraStack[_Stackpos - 1] = paramCollection;
		}
	}

	private bool AddExtraAndIdentifier()
	{
		if (success)
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		else
			_TBStack[_Stackpos]?.Add(new("type", pos, pos + 1, container) { Extra = NullType });
		if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection)
			paramCollection.Add((success ? (NStarType?)extra : null) ?? NullType);
		if (lexems[pos].Type == LexemType.Identifier)
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			if (_ExtraStack[_Stackpos - 1] is List<object> paramCollection2)
				paramCollection2.Add(lexems[pos].String);
			pos++;
			return true;
		}
		return false;
	}

	private bool AddUserDefinedProperty()
	{
		if (_ExtraStack[_Stackpos - 1] is not List<object> paramCollection)
			return Default();
		var NStarType = (NStarType)paramCollection[1];
		if (!C.UserDefinedProperties.TryGetValue(container, out var containerProperties))
		{
			containerProperties = [];
			C.UserDefinedProperties.Add(container, containerProperties);
		}
		var attributes = (PropertyAttributes)paramCollection[0];
		var name = (String)paramCollection[2];
		if (containerProperties.ContainsKey(name)
			|| C.UserDefinedMethods.TryGetValue(container, out var containerMethods) && containerMethods.ContainsKey(name))
			GenerateMessage(0x204B, _TBStack[_Stackpos]?.Pos ?? treeBranch?.Pos ?? 0, true, name);
		if ((attributes & (PropertyAttributes.Private | PropertyAttributes.Protected | PropertyAttributes.Internal
			| PropertyAttributes.SetOnce | PropertyAttributes.Required))
			== (PropertyAttributes.SetOnce | PropertyAttributes.Required))
		{
			var userDefinedType = C.UserDefinedTypes[SplitType(container)];
			userDefinedType.Restrictions.Add(new(false, NStarType, name));
			return EndWithEmpty();
		}
		if (treeBranch is null)
			containerProperties.TryAdd(name, new(NStarType, attributes, []));
		else if (treeBranch.Length == 0 && TryParse(treeBranch.Name.AsSpan(), out var value))
			containerProperties.TryAdd(name, new(NStarType, attributes, value.ToString(true)));
		else if (treeBranch.Name == "Expr" && treeBranch.Length == 1 && treeBranch[0].Length == 0
			&& TryParse(treeBranch[0].Name.AsSpan(), out value))
			containerProperties.TryAdd(name, new(NStarType, attributes, value.ToString(true)));
		else
			containerProperties.TryAdd(name, new(NStarType, attributes, []));
		var t = C.UserDefinedTypes[SplitType(container)];
		if ((attributes & PropertyAttributes.Static) == 0)
		{
			t.Decomposition ??= [];
			t.Decomposition.TryAdd(name, new("type", pos, container) { Extra = NStarType });
			C.UserDefinedTypes[SplitType(container)] = t;
			if (!C.UserDefinedPropertiesMapping.TryGetValue(container, out var containerPropertiesMapping))
			{
				containerPropertiesMapping = [];
				C.UserDefinedPropertiesMapping.Add(container, containerPropertiesMapping);
			}
			containerPropertiesMapping.TryAdd(name, containerPropertiesMapping.Length);
		}
		if (!C.UserDefinedPropertiesOrder.TryGetValue(container, out var containerPropertiesOrder))
		{
			containerPropertiesOrder = [];
			C.UserDefinedPropertiesOrder.Add(container, containerPropertiesOrder);
		}
		containerPropertiesOrder.Add(name);
		return Default();
	}

	private bool AddUserDefinedConstant()
	{
		if (_ExtraStack[_Stackpos - 1] is not List<object> paramCollection)
			return Default();
		var NStarType = (NStarType)paramCollection[1];
		if (!C.UserDefinedConstants.TryGetValue(container, out var containerConstants))
		{
			containerConstants = [];
			C.UserDefinedConstants.Add(container, containerConstants);
		}
		var attributes = (ConstantAttributes)paramCollection[0];
		var name = (String)paramCollection[2];
		if (containerConstants.ContainsKey(name))
		{
			GenerateMessage(0x2021, start, true, name);
			return EndWithEmpty();
		}
		if (treeBranch is null)
			containerConstants.Add(name, new(NStarType, attributes, new(NullString, 0, [])));
		else if (treeBranch.Length == 0 && TryParse(treeBranch.Name.AsSpan(), out var value))
			containerConstants.Add(name, new(NStarType, attributes, new(value.ToString(true),
				treeBranch.Pos, treeBranch.Container)
			{
				Extra = value.GetNStarType()
			}));
		else if (treeBranch.Name == "Expr" && treeBranch.Length == 1 && treeBranch[0].Length == 0
			&& TryParse(treeBranch[0].Name.AsSpan(), out value))
			containerConstants.Add(name, new(NStarType, attributes, new(value.ToString(true),
				treeBranch.Pos, treeBranch.Container)
			{
				Extra = value.GetNStarType()
			}));
		else
			containerConstants.Add(name, new(NStarType, attributes, treeBranch));
		return Default();
	}

	private bool ValidateLexemOrEndWithError(String string_, bool addQuotes = false)
	{
		if (IsLexemOther(pos, string_))
		{
			pos++;
			return true;
		}
		else
			return EndWithError(0x2008, pos, false, addQuotes ? "\"" + string_ + "\"" : string_);
	}

	private bool ActionChain()
	{
		SkipSemicolonsAndNewLines();
		if (pos >= end)
			return Default();
		else if (IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure))
			return IncreaseStack(nameof(Main), currentTask: nameof(ActionChain2), applyCurrentTask: true);
		else if (IsCurrentLexemOther(ClosingFigure))
			return Default();
		if (CheckBlockToJump(nameof(Function)) && registeredTypesPos < registeredTypes.Length
			&& blocksToJump[blocksToJumpPos].Start >= pos && blocksToJump[blocksToJumpPos].End <= end)
			return Default();
		if (lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "goto"
			&& lexems[pos + 1].Type == LexemType.Identifier)
		{
			GenerateMessage(0x2048, pos, true);
			return EndActionChain();
		}
		if (lexems[pos].Type != LexemType.Keyword && lexems[pos].String != "try")
			return IncreaseStack("Expr", currentTask: nameof(ActionChain3), applyCurrentTask: true);
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemKeyword("loop"))
		{
			_PosStack[_Stackpos] = ++pos;
			if (_TBStack[_Stackpos] is null)
				_TBStack[_Stackpos] = new(nameof(Main), pos - 1, pos, container);
			_TBStack[_Stackpos]?.Add(new("loop", pos - 1, pos, container));
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(ActionChain));
			if (pos < end && !IsCurrentLexemOperator(":"))
				return true;
			if (!C.AllowedTechnicalFeatures.Contains(("LABELED_LOOP", lexems[pos].LineN)))
				GenerateMessage(0x2007, pos, false);
			_PosStack[_Stackpos] = ++pos;
			if (pos >= end || lexems[pos].Type != LexemType.Identifier)
			{
				GenerateMessage(0x2001, pos, false);
				return true;
			}
			_TBStack[_Stackpos]?[^1].Add(new("Label", new(lexems[pos].String, pos, container)));
			_PosStack[_Stackpos] = ++pos;
			return true;
		}
		var newTask = lexems[pos].String.AsSpan() switch
		{
			"if" or "else" => nameof(Condition),
			Repeat or WhileString => nameof(WhileRepeat),
			"for" => nameof(For),
			"continue" or Break => nameof(SpecialAction),
			ReturnString => nameof(Return),
			"try" => nameof(Try),
			NullString when pos + 1 < end && IsLexemKeyword(pos + 1, [nameof(Function), "Operator", "Extent"]) =>
				nameof(Main),
			_ => "Expr",
		};
		return IncreaseStack(newTask, currentTask: newTask == "Expr"
			? nameof(ActionChain3) : nameof(ActionChain2), applyPos: true, applyCurrentTask: true);
	}

	private bool ActionChain2()
	{
		if (!success)
			return IncreaseStack("Expr", currentTask: nameof(ActionChain3), pos_: pos, applyPos: true, applyCurrentTask: true,
				currentExtra: new List<object>());
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (treeBranch is null
			|| treeBranch.Length == 0 && treeBranch.Name.AsSpan() is not (nameof(Main) or WhileString or WhileNot))
			return EndActionChain();
		if (_TaskStack[_Stackpos - 1] == nameof(Main2))
		{
			if (_TBStack[_Stackpos] is null)
				_TBStack[_Stackpos] = treeBranch;
			else if (_TBStack[_Stackpos] is null || treeBranch.Name.AsSpan() is nameof(Main)
				&& (treeBranch.Length == 1 || treeBranch[0].Name.AsSpan() is ElseIf or ElseIfNot or "else"))
				(_TBStack[_Stackpos] ??= new(nameof(Main), treeBranch.Pos, container))?.AddRange(treeBranch.Elements);
			else
				_TBStack[_Stackpos]?.Add(treeBranch);
		}
		else
		{
			if (treeBranch.Name == nameof(Main) && (treeBranch.Length == 1 || treeBranch.Length > 1
				&& treeBranch[0].Name.AsSpan() is ElseIf or ElseIfNot or "else"))
				_TBStack[_Stackpos]?.AddRange(treeBranch.Elements);
			else
				_TBStack[_Stackpos]?.Add(treeBranch);
			if (pos < end && IsCurrentLexemKeyword("else") && _TBStack[_Stackpos]?[^2]?.Name != "else")
			{
				_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Condition));
				return true;
			}
		}
		if (_Stackpos >= 2 && _TaskStack[_Stackpos] == nameof(ActionChain2)
			&& _TaskStack[_Stackpos - 1] == nameof(ActionChain2) && _TaskStack[_Stackpos - 2] == nameof(ActionChain2)
			&& _TaskStack[_Stackpos - 3] == nameof(Main2) && _TBStack[_Stackpos - 3] is not null
			&& _TBStack[_Stackpos - 1]!.Length >= 1 && _TBStack[_Stackpos - 1]![^1].Name.AsSpan() is Repeat or "for"
			&& _TBStack[_Stackpos]!.Length >= 1 && _TBStack[_Stackpos]![0].Name.AsSpan() is "if" or "if!"
			&& IsLexemKeyword(_TBStack[_Stackpos]![0].Pos, [WhileString, WhileNot]))
		{
			_TBStack[_Stackpos]?.Add(new("else", pos - 1, container));
			_TBStack[_Stackpos]?.Add(new(Break, pos - 1, container));
		}
		return Default();
	}

	private bool ActionChain3()
	{
		if (success && treeBranch is not null && treeBranch.Length != 0
			&& (_Stackpos >= 2 && _TaskStack[_Stackpos - 2] == LambdaExpr4
			|| pos >= end || !ValidateEndOrLexem("\r\n", true)))
		{
			_PosStack[_Stackpos] = pos;
			if (_TaskStack[_Stackpos - 1] == nameof(Main2))
				return ChangeTaskAndAppendBranch(nameof(Main));
			_TBStack[_Stackpos]?.Add(treeBranch);
			if (pos < end && IsCurrentLexemKeyword("else"))
			{
				_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(Condition));
				return true;
			}
			return Default();
		}
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return Default();
		}
		else if (IsLexemKeyword(pos, ["switch", "case", "delete"]))
			GenerateMessage(0x201E, pos, false, lexems[pos].String);
		else if (!IsStopLexem(pos))
			GenerateMessage(0x2007, pos, false);
		return EndActionChain();
	}

	private bool EndActionChain()
	{
		pos--;
		if (pos >= 0 && IsLexemKeyword(pos, ["else", "loop"])
			|| pos >= 1 && IsLexemKeyword(pos - 1, ["continue", Break]) && IsCurrentLexemTerminator())
		{
			_PosStack[_Stackpos] = pos;
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(ActionChain));
			AppendBranch(nameof(Main), treeBranch!);
			return true;
		}
		pos++;
		while (!IsStopLexem(pos))
		{
			pos++;
			if (pos >= end)
			{
				GenerateUnexpectedEndError();
				return EndWithEmpty();
			}
		}
		if (!IsLexemOther(pos, ["{", "}"]))
			pos++;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		return Default();
	}

	private bool ChangeTaskAndAppendBranch(String newTask)
	{
		_TaskStack[_Stackpos] = newTask;
		TransformErrorMessageAndAppendBranch(newTask);
		_TBStack[_Stackpos + 1] = null;
		return true;
	}

	private bool Condition()
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemKeyword("if"))
		{
			pos++;
			if (pos >= end)
			{
				GenerateUnexpectedEndError();
				return EndWithEmpty();
			}
			else if (IsCurrentLexemOperator("!"))
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
				_TBStack[_Stackpos]?.Add(new("if!", pos - 1, pos, container));
				pos++;
			}
			else
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
				_TBStack[_Stackpos]?.Add(new("if", pos - 1, pos, container));
			}
		}
		else if (IsCurrentLexemKeyword("else"))
		{
			pos++;
			if (pos >= end)
			{
				GenerateUnexpectedEndError();
				return EndWithEmpty();
			}
			else if (!IsCurrentLexemKeyword("if"))
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
				_TBStack[_Stackpos]?.Add(new("else", pos - 1, pos, container));
				_ErLStack[_Stackpos].AddRange(errors ?? []);
				_PosStack[_Stackpos] = pos;
				_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(ActionChain));
				return true;
			}
			pos++;
			if (pos >= end)
			{
				GenerateUnexpectedEndError();
				return EndWithEmpty();
			}
			else if (IsCurrentLexemOperator("!"))
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 2, container);
				_TBStack[_Stackpos]?.Add(new(ElseIfNot, pos - 2, pos, container));
				pos++;
			}
			else
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 2, container);
				_TBStack[_Stackpos]?.Add(new(ElseIf, pos - 2, pos, container));
			}
		}
		else
			return EndWithError(0x200F, pos, false);
		if (ValidateEndOrLexem(OpeningRound))
			return EndWithEmpty();
		else
			return IncreaseStack("Expr", currentTask: "Condition2", pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool Condition2_WhileRepeat2_For3()
	{
		if (!success || treeBranch is null)
		{
			GenerateMessage(0x200E, pos, true);
			return EndWithEmpty();
		}
		if (_Stackpos >= 2 && _TaskStack[_Stackpos - 1] == nameof(ActionChain2)
			&& _TaskStack[_Stackpos - 2] == nameof(Main2) && _TBStack[_Stackpos - 2] is not null
			&& _TBStack[_Stackpos - 2]!.Length >= 2 && _TBStack[_Stackpos - 2]![^2].Name == "loop")
		{
			if (pos >= end || !IsCurrentLexemOther(ClosingRound))
			{
				GenerateMessage(0x200B, pos, true);
				return EndWithEmpty();
			}
			pos++;
			if (pos >= end || !IsCurrentLexemTerminator())
			{
				GenerateMessage(0x2002, pos, false);
				return EndWithEmpty();
			}
			if (_TBStack[_Stackpos - 2]![^2].Length != 0)
			{
				GenerateMessage(0x2044, pos, false);
				return EndWithEmpty();
			}
			_TBStack[_Stackpos - 2]![^2].Name = "loop-while";
			if (_TBStack[_Stackpos]!.Length != 0 && _TBStack[_Stackpos]![0].Name == WhileNot)
				_TBStack[_Stackpos - 2]![^2].Name.Add('!');
			_TBStack[_Stackpos - 2]![^2].Add(treeBranch);
			return Default();
		}
		if (pos >= end)
		{
			GenerateUnexpectedEndError(true);
			return EndWithEmpty();
		}
		else if (IsCurrentLexemOther(ClosingRound))
		{
			_PosStack[_Stackpos] = ++pos;
			_TBStack[_Stackpos]?[^1].Add(treeBranch);
		}
		else
		{
			GenerateMessage(0x200B, pos, true);
			CloseBracket(ref pos, ")", ref errors, false);
			_TBStack[_Stackpos]?[^1].Add(new(False, treeBranch?.Pos ?? start + 2, container));
			return Default();
		}
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (pos < end && IsCurrentLexemOther(";") && lexems[pos].LineN == lexems[pos - 1].LineN)
			GenerateMessage(0x8001, pos, false);
		_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(ActionChain));
		return true;
	}

	private bool ValidateEndOrLexem(string string_, bool addQuotes = false) =>
		ValidateEndOrLexem(String.ReturnOrConstruct(string_), addQuotes);

	private bool ValidateEndOrLexem(String string_, bool addQuotes = false)
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return true;
		}
		else if (IsLexemOther(pos, string_))
		{
			pos++;
			return false;
		}
		else if (string_ == "\r\n")
		{
			GenerateMessage(0x2008, pos, true, "end of the line");
			return true;
		}
		else
		{
			GenerateMessage(0x2008, pos, true, addQuotes ? "\"" + string_ + "\"" : string_);
			return true;
		}
	}

	private bool WhileRepeat()
	{
		if (IsLexemKeyword(pos, WhileString))
		{
			pos++;
			var reduceToCondition = _Stackpos >= 3 && _TaskStack[_Stackpos - 1] == nameof(ActionChain2)
				&& _TaskStack[_Stackpos - 2] == nameof(ActionChain2)
				&& _TaskStack[_Stackpos - 3] == nameof(Main2) && _TBStack[_Stackpos - 3] is not null
				&& _TBStack[_Stackpos - 3]!.Length != 0 && _TBStack[_Stackpos - 1]![^1].Name.AsSpan() is "for" or Repeat;
			if (pos >= end)
			{
				GenerateUnexpectedEndError();
				return EndWithEmpty();
			}
			else if (IsCurrentLexemOperator("!"))
			{
				pos++;
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
				_TBStack[_Stackpos]?.Add(new(reduceToCondition ? "if!" : WhileNot, pos - 2, pos, container));
			}
			else
			{
				_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
				_TBStack[_Stackpos]?.Add(new(reduceToCondition ? "if" : WhileString, pos - 1, pos, container));
			}
		}
		else if (IsLexemKeyword(pos, Repeat))
		{
			pos++;
			_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
			_TBStack[_Stackpos]?.Add(new(Repeat, pos - 1, pos, container));
		}
		else
			return _SuccessStack[_Stackpos] = false;
		if (ValidateEndOrLexem(OpeningRound))
			return EndWithEmpty();
		else
			return IncreaseStack("Expr", currentTask: "WhileRepeat2", pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool For()
	{
		if (IsLexemKeyword(pos, ["for", "foreach"]))
		{
			pos++;
			_TBStack[_Stackpos] ??= new(nameof(Main), pos - 1, container);
			_TBStack[_Stackpos]?.Add(new("for", pos - 1, pos, container));
		}
		else
			return _SuccessStack[_Stackpos] = false;
		if (ValidateEndOrLexem(OpeningRound))
			return EndWithEmpty();
		else
			return IncreaseStack(nameof(Type), currentTask: nameof(For2), pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool For2()
	{
		if (!success || treeBranch is null || treeBranch.Name != "type" || treeBranch.Extra is not NStarType NStarType)
		{
			NStarType = GetPrimitiveType("var");
			treeBranch = new("type", pos, pos + 1, container) { Extra = NStarType };
		}
		if (pos >= end)
		{
			GenerateUnexpectedEndError(true);
			return EndWithEmpty();
		}
		else if (lexems[pos].Type == LexemType.Identifier)
		{
			ValidateLocalName(NStarType);
			_TBStack[_Stackpos]?[^1]?.Add(new(Declaration, [treeBranch, new(lexems[pos].String, pos, pos + 1, container)]));
			pos++;
		}
		else
		{
			GenerateMessage(0x2001, pos, true);
			return EndWithEmpty();
		}
		if (pos >= end)
		{
			GenerateUnexpectedEndError(true);
			return EndWithEmpty();
		}
		else if (lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "in")
			pos++;
		else
		{
			GenerateMessage(0x2013, pos, true);
			return EndWithEmpty();
		}
		return IncreaseStack(LambdaExpr, currentTask: "For3", pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool SpecialAction()
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (lexems[pos].Type == LexemType.Keyword && (lexems[pos].String == "continue" || lexems[pos].String == Break))
		{
			pos++;
			if (pos >= end)
			{
				GenerateUnexpectedEndError(true);
				return EndWithEmpty();
			}
			else if (lexems[pos - 1].String == Break && lexems[pos].Type == LexemType.Identifier)
			{
				_TBStack[_Stackpos] = new(lexems[pos - 1].String, new(lexems[pos].String, pos - 1, container));
				pos++;
				if (pos >= end)
				{
					GenerateUnexpectedEndError(true);
					return EndWithEmpty();
				}
				else if (!IsCurrentLexemTerminator())
				{
					GenerateMessage(0x2002, pos, true);
					return EndWithEmpty();
				}
			}
			else if (IsCurrentLexemTerminator())
				_TBStack[_Stackpos] = new(lexems[pos - 2].String, pos - 2, pos, container);
			else
			{
				GenerateMessage(0x2002, pos, true);
				return EndWithEmpty();
			}
			return Default();
		}
		else
			return EndWithError(0x2011, pos, false);
	}

	private bool Return()
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemKeyword(ReturnString))
		{
			pos++;
			_TBStack[_Stackpos] = new(ReturnString, pos - 1, pos, container);
		}
		else
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemTerminator())
		{
			GenerateMessage(0x8002, pos - 1, false);
			_TBStack[_Stackpos]?.Add(new(NullString, pos - 1, container));
			return Default();
		}
		return IncreaseStack("Expr", currentTask: nameof(Return2), pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool Return2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || IsCurrentLexemTerminator())
			return EndWithAdding(true);
		else
		{
			GenerateMessage(0x2002, pos, true);
			return EndWithEmpty();
		}
	}

	private bool Try()
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (!(lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "try"))
			return _SuccessStack[_Stackpos] = false;
		pos++;
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (!(IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)))
		{
			GenerateMessage(0x2003, pos, true);
			return EndWithEmpty();
		}
		pos += IsCurrentLexemOther("\r\n") ? 1 : 0;
		return IncreaseStack(nameof(Main), currentTask: nameof(Try2), pos_: pos + 1, applyPos: true,
			applyCurrentTask: true, container_: new(container.Append(new(BlockType.Unnamed,
			"#" + (container.Length == 0 ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++).ToString(), 1))));
	}

	private bool Try2()
	{
		if (!success || treeBranch is null || treeBranch.Name != nameof(Main))
			return _SuccessStack[_Stackpos] = false;
		if (!IsCurrentLexemOther(ClosingFigure))
		{
			GenerateMessage(0x2004, pos, true);
			return EndWithEmpty();
		}
		pos++;
		_TBStack[_Stackpos] = new(nameof(Try), treeBranch, container);
		return IncreaseStack(nameof(Catch), currentTask: nameof(Try3), applyPos: true, applyCurrentTask: true);
	}

	private bool Try3()
	{
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (!success || treeBranch is null)
			return Default();
		if (treeBranch.Name != nameof(Catch))
			return _SuccessStack[_Stackpos] = false;
		_TBStack[_Stackpos]?.Add(treeBranch);
		return IncreaseStack(nameof(Catch), currentTask: nameof(Try3), applyPos: true, applyCurrentTask: true);
	}

	private bool Try4()
	{
		if (!success || treeBranch is null)
			return Default();
		_TBStack[_Stackpos]?.Add(treeBranch);
		return Default();
	}

	private bool Catch()
	{
		if (!(pos < end && lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "catch"))
			return EndWithEmpty();
		pos++;
		if (pos >= end)
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		else if (IsCurrentLexemOther(OpeningRound))
		{
			return IncreaseStack(nameof(Type), currentTask: nameof(Catch2),
				pos_: pos + 1, applyPos: true, applyCurrentTask: true);
		}
		else if (!(IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)))
		{
			GenerateMessage(0x2008, pos, true, "\"(\" or \"{\"");
			return EndWithEmpty();
		}
		pos += IsCurrentLexemOther("\r\n") ? 1 : 0;
		container = new(container.Append(new(BlockType.Unnamed,
			"#" + (container.Length == 0 ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++).ToString(), 1)));
		_TBStack[_Stackpos] = new(nameof(Catch), [new("type", pos, container) { Extra = ExceptionType }]);
		return IncreaseStack(nameof(Main), currentTask: nameof(Catch4), pos_: pos + 1, applyPos: true,
			applyCurrentTask: true, container_: new(container));
	}

	private bool Catch2()
	{
		if (!success || treeBranch is null)
		{
			treeBranch = new("type", pos, container) { Extra = ExceptionType };
			if (lexems[pos].Type != LexemType.Identifier)
			{
				GenerateMessage(0x2008, pos, false, "exception type and/or identifier");
				return EndWithEmpty();
			}
		}
		if (treeBranch.Extra is not NStarType ExceptionNStarType)
		{
			GenerateMessage(0x2008, treeBranch.Pos, false, "exception type and/or identifier");
			return EndWithEmpty();
		}
		if (!C.IsEqualOrDerived(ExceptionNStarType, ExceptionType))
		{
			GenerateMessage(0x2029, pos, false, ExceptionNStarType);
			return EndWithEmpty();
		}
		if (pos >= end || !IsCurrentLexemOther(ClosingRound))
		{
			if (pos < end && lexems[pos].Type == LexemType.Identifier)
				treeBranch = new(Declaration, [treeBranch, new(lexems[pos].String, pos++, container)]);
			else
			{
				GenerateMessage(0x2008, pos, true, "identifier or \")\"");
				return EndWithEmpty();
			}
		}
		pos++;
		_TBStack[_Stackpos] = new(nameof(Catch), treeBranch);
		if (IsCurrentLexemKeyword("if"))
		{
			pos++;
			if (!IsCurrentLexemOther(OpeningRound))
			{
				GenerateMessage(0x200A, pos, false);
				return EndWithEmpty();
			}
			return IncreaseStack("Expr", currentTask: nameof(Catch3),
				pos_: pos + 1, applyPos: true, applyCurrentTask: true);
		}
		else if (!(IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)))
		{
			GenerateMessage(0x2008, pos, false, "\"if\" or \"{\"");
			return EndWithEmpty();
		}
		pos += IsCurrentLexemOther("\r\n") ? 1 : 0;
		if (ExceptionNStarType.Equals(ExceptionType))
			_TaskStack[_Stackpos - 1] = nameof(Try4);
		container = new(container.Append(new(BlockType.Unnamed,
			"#" + (container.Length == 0 ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++).ToString(), 1)));
		return IncreaseStack(nameof(Main), currentTask: nameof(Catch4), pos_: pos + 1, applyPos: true,
			applyCurrentTask: true, container_: new(container));
	}

	private bool Catch3()
	{
		if (!success || treeBranch is null)
			return _SuccessStack[_Stackpos] = false;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos]?.Add(treeBranch);
		if (!IsCurrentLexemOther(ClosingRound))
		{
			GenerateMessage(0x200B, pos, false);
			return EndWithEmpty();
		}
		pos++;
		if (!(IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)))
		{
			GenerateMessage(0x2003, pos, false);
			return EndWithEmpty();
		}
		pos += IsCurrentLexemOther("\r\n") ? 1 : 0;
		container = new(container.Append(new(BlockType.Unnamed,
			"#" + (container.Length == 0 ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++).ToString(), 1)));
		return IncreaseStack(nameof(Main), currentTask: nameof(Catch4), pos_: pos + 1, applyPos: true,
			applyCurrentTask: true, container_: new(container));
	}

	private bool Catch4()
	{
		if (!success || treeBranch is null || treeBranch.Name != nameof(Main))
			return _SuccessStack[_Stackpos] = false;
		if (!IsCurrentLexemOther(ClosingFigure))
		{
			GenerateMessage(0x2004, pos, true);
			return EndWithEmpty();
		}
		pos++;
		return EndWithAdding(true);
	}

	private bool Expr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
	}

	private bool List2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsCurrentLexemOperator(","))
		{
			if (_TaskStack[_Stackpos - 1] == nameof(HypernameCall)
				|| _TaskStack[_Stackpos - 1] == nameof(Expr2)
				&& _TaskStack[_Stackpos - 2].AsSpan() is nameof(BasicExpr2) or nameof(TypeInt2)
				|| _TaskStack[_Stackpos - 1] == nameof(TypeChainIteration2))
			{
				pos++;
				_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			}
			else
			{
				_TBStack[_Stackpos] = treeBranch;
				return Default();
			}
		}
		else
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (_TaskStack[_Stackpos - 1] == nameof(HypernameCall)
				|| _TBStack[_Stackpos] is not null && _TBStack[_Stackpos]?.Length != 0
				&& _TaskStack[_Stackpos - 1] == nameof(Expr2)
				&& _TaskStack[_Stackpos - 2].AsSpan() is nameof(BasicExpr2) or nameof(TypeInt2)
				|| _TaskStack[_Stackpos - 1] == nameof(TypeChainIteration2))
				_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			else
				_TBStack[_Stackpos] = treeBranch;
			return Default();
		}
		return IncreaseStack(LambdaExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool LambdaExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end)
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		if (IsCurrentLexemKeyword("switch"))
		{
			pos++;
			if (!(IsCurrentLexemOther(OpeningFigure)
				|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure)))
				return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
			pos += IsCurrentLexemOther("\r\n") ? 2 : 1;
			SkipSemicolonsAndNewLines();
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new("switch", pos - 2, container));
			return IncreaseStack(Switch, currentTask: nameof(LambdaExpr5),
				pos_: pos, applyPos: true, applyCurrentTask: true);
		}
		if (!IsCurrentLexemOperator("=>"))
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		pos++;
		if (IsCurrentLexemOther(OpeningFigure)
			|| pos + 1 < end && IsCurrentLexemOther("\r\n") && IsLexemOther(pos + 1, OpeningFigure))
		{
			pos += IsCurrentLexemOther("\r\n") ? 2 : 1;
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			return IncreaseStack(nameof(Main), currentTask: LambdaExpr4,
				pos_: pos, applyPos: true, applyCurrentTask: true);
		}
		_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
		return IncreaseStack(LambdaExpr, currentTask: "LambdaExpr3",
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool LambdaExpr3_4()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (task == LambdaExpr4 ^ IsCurrentLexemOther(ClosingFigure))
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		if (task == LambdaExpr4)
			pos++;
		else if (treeBranch is not null)
			treeBranch = new(nameof(Main), new(ReturnString, new("Expr", treeBranch)))
			{
				Pos = treeBranch.Pos
			};
		var localTreeBranch = _TBStack[_Stackpos];
		localTreeBranch?.Name = Lambda;
		if (localTreeBranch is not null && localTreeBranch.Length == 1
			&& localTreeBranch[0].Name.AsSpan() is Assignment or DeclarationAssignment)
		{
			var assignmentBranch = localTreeBranch[0];
			localTreeBranch.RemoveAt(0);
			assignmentBranch[0] = new(Lambda, [assignmentBranch[0], treeBranch!]);
			_TBStack[_Stackpos] = assignmentBranch;
			return Default();
		}
		return EndWithAddingOrAssigning(true, localTreeBranch?.Length ?? 0);
	}

	private bool LambdaExpr5()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (!IsCurrentLexemOther(ClosingFigure))
		{
			GenerateUnexpectedEndError();
			return EndWithEmpty();
		}
		pos++;
		var localTreeBranch = _TBStack[_Stackpos];
		if (localTreeBranch is not null && treeBranch is not null)
		{
			localTreeBranch.Name = "SwitchExpr";
			localTreeBranch[^1].AddRange(treeBranch.Elements);
		}
		if (localTreeBranch is not null && localTreeBranch.Length == 2
			&& localTreeBranch[0].Name.AsSpan() is Assignment or DeclarationAssignment)
		{
			var assignmentBranch = localTreeBranch[0];
			var switchBranch = localTreeBranch[1];
			localTreeBranch.RemoveAt(0);
			assignmentBranch[0] = new("SwitchExpr", [assignmentBranch[0], switchBranch]);
			_TBStack[_Stackpos] = assignmentBranch;
			return Default();
		}
		return Default();
	}

	private bool Switch2()
	{
		if (!success || _TBStack[_Stackpos] is null || treeBranch is null)
		{
			GenerateMessage(0x2033, pos, false);
			return SwitchFail();
		}
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (pos < end && IsCurrentLexemKeyword("if"))
		{
			pos++;
			_TBStack[_Stackpos]?.Add(new("case", treeBranch));
			return IncreaseStack(AssignedExpr, currentTask: nameof(Switch5),
				pos_: pos, applyPos: true, applyCurrentTask: true);
		}
		if (pos >= end || !IsCurrentLexemOperator("=>"))
		{
			GenerateMessage(0x2008, pos, false, "\"if\" or =>");
			return SwitchFail();
		}
		pos++;
		_TBStack[_Stackpos]?.Add(new("case", treeBranch));
		return IncreaseStack(AssignedExpr, currentTask: "Switch3",
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool Switch3_4()
	{
		if (!success || _TBStack[_Stackpos] is null || _TBStack[_Stackpos]!.Length == 0 || treeBranch is null)
		{
			GenerateMessage(0x200E, pos, false);
			return SwitchFail();
		}
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (IsCurrentLexemOther(ClosingFigure) && lexems[pos].LineN == lexems[_TBStack[_Stackpos - 1]!.Pos].LineN)
		{
			_TBStack[_Stackpos]![^1].Add(treeBranch);
			return Default();
		}
		if (pos >= end || !IsCurrentLexemOperator(","))
		{
			if (IsCurrentLexemOther(ClosingFigure))
				GenerateMessage(0x2008, pos, false,
					"comma; no final comma is allowed only if the switch expression is single-line");
			else if (pos + 1 < end && IsLexemOther(pos + 1, ClosingFigure))
				GenerateMessage(0x2008, pos + 1, false,
					"comma; no final comma is allowed only if the switch expression is single-line");
			else
				GenerateMessage(0x2008, pos, false, "comma");
			return SwitchFail();
		}
		pos++;
		SkipSemicolonsAndNewLines();
		if (IsCurrentLexemOther(ClosingFigure))
		{
			_TBStack[_Stackpos]![^1].Add(treeBranch);
			return Default();
		}
		if (task == "Switch4")
		{
			GenerateMessage(0x2034, pos, false);
			return SwitchFail();
		}
		if (!IsCurrentLexemKeyword("_"))
		{
			_TBStack[_Stackpos]![^1].Add(treeBranch);
			return IncreaseStack(IsXorExpr, currentTask: nameof(Switch2),
				pos_: pos, applyPos: true, applyCurrentTask: true);
		}
		_TBStack[_Stackpos]![^1].Add(treeBranch);
		_TBStack[_Stackpos]?.Add(new("case", new("_", pos, container) { Extra = NullType }));
		pos++;
		if (pos < end && IsCurrentLexemKeyword("if"))
		{
			pos++;
			return IncreaseStack(AssignedExpr, currentTask: nameof(Switch5),
				pos_: pos, applyPos: true, applyCurrentTask: true);
		}
		if (pos >= end || !IsCurrentLexemOperator("=>"))
		{
			GenerateMessage(0x2008, pos, false, "=>");
			return SwitchFail();
		}
		pos++;
		return IncreaseStack(AssignedExpr, currentTask: "Switch4",
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool Switch5()
	{
		if (!success || _TBStack[_Stackpos] is null || _TBStack[_Stackpos]!.Length == 0 || treeBranch is null)
		{
			GenerateMessage(0x200E, pos, false);
			return SwitchFail();
		}
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (pos >= end || !IsCurrentLexemOperator("=>"))
		{
			GenerateMessage(0x2008, pos, false, "=>");
			CloseBracket(ref pos, ClosingFigure, ref errors, false);
			pos--;
			return EndWithEmpty();
		}
		pos++;
		_TBStack[_Stackpos]![^1].Add(treeBranch);
		return IncreaseStack(AssignedExpr, currentTask: "Switch3",
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}
	private bool SwitchFail()
	{
		CloseBracket(ref pos, ClosingFigure, ref errors, false);
		pos--;
		return EndWithEmpty();
	}

	private bool AssignedExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || !IsLexemOperator(pos, AssignmentOperators))
		{
			if (pos < end && !IsCurrentLexemOther(ClosingRound))
				CloseTempTypes();
			return EndWithAddingOrAssigning(true, 0);
		}
		if (treeBranch is null || treeBranch.Name != Declaration && treeBranch.Name != nameof(Hypername))
		{
			GenerateMessage(0x201D, pos, false);
			_TBStack[_Stackpos]?.Insert(new TreeBranch(NullString, pos, pos + 1, container));
			while (!IsStopLexem())
				pos++;
			return Default();
		}
		_TBStack[_Stackpos]?.Insert([treeBranch, new(lexems[pos].String, pos, pos + 1, container)]);
		_TBStack[_Stackpos]?.Name
			= String.ReturnOrConstruct(treeBranch.Name == Declaration ? DeclarationAssignment : Assignment);
		pos++;
		if (treeBranch.Name == Declaration && treeBranch.Length == 2
			&& treeBranch[0].Name == "type" && treeBranch[0].Extra is NStarType VarNStarType
			&& VarNStarType.MainType.TryPeek(out var block) && block.BlockType == BlockType.Primitive && block.Name == "var"
			&& C.UserDefinedConstants.TryGetValue(treeBranch[1].Container, out var containerConstants)
			&& containerConstants.TryGetValue(treeBranch[1].Name, out var constant)
			&& constant.NStarType.Equals(VarNStarType) && VarNStarType.ExtraTypes.Length == 0)
		{
			if (!IsCurrentLexemKeyword("new"))
				return IncreaseStack(QuestionExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
			if (pos + 1 >= end)
				return EndWithAddingOrAssigning(true, 0);
			else if (IsLexemOther(pos + 1, OpeningSquare) || lexems[pos + 1].Type == LexemType.Identifier
				&& !(C.UserDefinedNamespaces.Contains(lexems[pos + 1].String)
				|| CheckContainer(container, stack => C.ExtraTypeExists(stack, lexems[pos + 1].String, out _), out _))
				&& (lexems[pos + 1].String == nameof(Dictionary<,>)
				|| pos + 5 < end && lexems[pos + 1].String == SystemName && IsLexemOperator(pos + 2, ".")
				&& lexems[pos + 1].Type == LexemType.Identifier && lexems[pos + 3].String == CollectionsName
				&& IsLexemOperator(pos + 4, ".")
				&& lexems[pos + 5].Type == LexemType.Identifier && lexems[pos + 5].String == nameof(Dictionary<,>)))
				return IncreaseStack(nameof(Hypername), pos_: pos, applyPos: true, applyCurrentErl: true);
			else
				return IncreaseStack(QuestionExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
		}
		if (!(treeBranch.Name == Declaration && treeBranch.Length == 2
			&& treeBranch[0].Name == "type" && treeBranch[0].Extra is NStarType DictionaryNStarType
			&& DictionaryNStarType.MainType.Equals(DictionaryBlockStack)
			&& C.UserDefinedConstants.TryGetValue(treeBranch[1].Container, out containerConstants)
			&& containerConstants.TryGetValue(treeBranch[1].Name, out constant)
			&& constant.NStarType.Equals(DictionaryNStarType) && DictionaryNStarType.ExtraTypes.Length == 2
			&& DictionaryNStarType.ExtraTypes[1].Name == "type"
			&& DictionaryNStarType.ExtraTypes[1].Extra is NStarType && pos < end))
			return IncreaseStack(QuestionExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
		if (IsCurrentLexemOther(OpeningRound))
		{
			pos++;
			return IncreaseStack(nameof(DictionaryExpr), currentTask: nameof(AssignedExpr3),
				pos_: pos, applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		if (!IsCurrentLexemKeyword("new"))
			return IncreaseStack(QuestionExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
		if (pos + 1 < end && IsLexemOther(pos + 1, OpeningRound))
		{
			pos += 2;
			SkipSemicolonsAndNewLines();
			return IncreaseStack(nameof(DictionaryExpr), currentTask: nameof(AssignedExpr3),
				pos_: pos, applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		return IncreaseStack(nameof(Hypername), pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool AssignedExpr3()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || !IsCurrentLexemOther(ClosingRound))
		{
			GenerateMessage(0x200B, pos, false);
			_TBStack[_Stackpos]?.Insert(new TreeBranch(NullString, pos, pos + 1, container));
			while (!IsStopLexem())
				pos++;
			return Default();
		}
		pos++;
		if (pos >= end || !IsCurrentLexemOther(ClosingRound))
			CloseTempTypes();
		return EndWithAddingOrAssigning(true, 0);
	}

	private void CloseTempTypes()
	{
		if (treeBranch is null)
			return;
		if (C.TempTypes.TryGetValue(container, out var containerTempTypes)
			&& C.Variables.TryGetValue(container, out _))
		{
			var wrongTempTypes = containerTempTypes.ToList((elem, index) => (elem, index))
				.FilterInPlace(x => treeBranch.Pos >= x.elem.StartPos && x.elem.EndPos < 0);
			for (var i = 0; i < wrongTempTypes.Length; i++)
			{
				var x = wrongTempTypes[i].elem;
				x.EndPos = pos;
				containerTempTypes[wrongTempTypes[i].index] = x;
			}
		}
	}

	private bool DictionaryExpr()
	{
		_TBStack[_Stackpos] = new("List", pos, pos + 1, container);
		if (ValidateDictionaryVar())
			return true;
		return IncreaseStack(LambdaExpr, currentTask: nameof(DictionaryExpr2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool DictionaryExpr2()
	{
		if (!success || treeBranch is null)
			return _SuccessStack[_Stackpos] = false;
		if (treeBranch.Name == "Expr" && treeBranch.Length == 3 && treeBranch[2].Name == ":")
		{
			treeBranch.Name = "List";
			treeBranch.RemoveAt(2);
		}
		if (pos < end && IsCurrentLexemOther(ClosingRound))
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (_TBStack[_Stackpos] is not null && (_TBStack[_Stackpos]!.Length == 0
				|| _TBStack[_Stackpos]![^1].Name == "List" && _TBStack[_Stackpos]![^1].Length == 2))
				_TBStack[_Stackpos]?.Add(treeBranch);
			else
				_TBStack[_Stackpos]?[^1] = new("List", [_TBStack[_Stackpos]![^1], treeBranch]);
			return Default();
		}
		if (pos < end && IsCurrentLexemOperator(":"))
		{
			_TBStack[_Stackpos]?.Add(treeBranch);
			pos++;
			SkipSemicolonsAndNewLines();
			return IncreaseStack(LambdaExpr, currentTask: nameof(DictionaryExpr3), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		if (pos >= end || !IsCurrentLexemOperator(","))
		{
			GenerateMessage(0x2008, pos, false, "\":\"");
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1),
				new TreeBranch(NullString, pos, pos + 1, container));
			while (!IsStopLexem())
				pos++;
			return Default();
		}
		_TBStack[_Stackpos]?.Add(treeBranch);
		pos++;
		SkipSemicolonsAndNewLines();
		if (ValidateDictionaryVar())
			return true;
		return IncreaseStack(LambdaExpr, currentTask: nameof(DictionaryExpr2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool DictionaryExpr3()
	{
		if (!success || treeBranch is null)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsCurrentLexemOther(ClosingRound))
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (_TBStack[_Stackpos] is not null && (_TBStack[_Stackpos]!.Length == 0
				|| _TBStack[_Stackpos]![^1].Name == "List" && _TBStack[_Stackpos]![^1].Length == 2))
				_TBStack[_Stackpos]?.Add(treeBranch);
			else
				_TBStack[_Stackpos]?[^1] = new("List", [_TBStack[_Stackpos]![^1], treeBranch]);
			return Default();
		}
		if (pos >= end || !IsCurrentLexemOperator(","))
		{
			GenerateMessage(0x2008, pos, false, "\":\"");
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1),
				new TreeBranch(NullString, pos, pos + 1, container));
			while (!IsStopLexem())
				pos++;
			return Default();
		}
		if (_TBStack[_Stackpos] is not null && (_TBStack[_Stackpos]!.Length == 0
			|| _TBStack[_Stackpos]![^1].Name == "List" && _TBStack[_Stackpos]![^1].Length == 2))
			_TBStack[_Stackpos]?.Add(treeBranch);
		else
			_TBStack[_Stackpos]?[^1] = new("List", [_TBStack[_Stackpos]![^1], treeBranch]);
		pos++;
		if (ValidateDictionaryVar())
			return true;
		return IncreaseStack(LambdaExpr, currentTask: nameof(DictionaryExpr2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool ValidateDictionaryVar()
	{
		if (!(pos + 1 < end && lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "var"
			&& lexems[pos + 1].Type == LexemType.Identifier
			&& _TBStack[_Stackpos - 1] is not null))
			return false;
		TreeBranch? targetBranch;
		if (_TBStack[_Stackpos - 1]!.Name == DeclarationAssignment
			&& _TBStack[_Stackpos - 1]!.Length == 2 && _TBStack[_Stackpos - 1]![0].Name == Declaration
			&& _TBStack[_Stackpos - 1]![0].Length == 2 && _TBStack[_Stackpos - 1]![0][0].Name == "type")
			targetBranch = _TBStack[_Stackpos - 1]![0][0];
		else if (_TBStack[_Stackpos - 1]!.Name == nameof(Hypername)
			&& _TBStack[_Stackpos - 1]!.Length == 2 && _TBStack[_Stackpos - 1]![0].Name == "new type")
			targetBranch = _TBStack[_Stackpos - 1]![0];
		else
			return false;
		if (!(targetBranch.Extra is NStarType DictionaryNStarType
			&& DictionaryNStarType.ExtraTypes.Length == 2 && DictionaryNStarType.ExtraTypes[0].Name == "type"
			&& DictionaryNStarType.ExtraTypes[0].Extra is NStarType NStarType))
			return false;
		_TBStack[_Stackpos + 1] = new(Declaration,
				[new("type", pos, container) { Extra = NStarType }, new(lexems[pos + 1].String, pos + 1, container)]);
		_SuccessStack[_Stackpos + 1] = true;
		_PosStack[_Stackpos] = pos += 2;
		_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(DictionaryExpr2));
		if (!C.Variables.TryGetValue(container, out var containerVariables))
		{
			containerVariables = [];
			C.Variables.Add(container, containerVariables);
		}
		containerVariables[lexems[pos - 1].String] = (NStarType, false);
		return true;
	}

	private bool PassExpr()
	{
		if (success)
			return EndWithAssigning(true);
		return _SuccessStack[_Stackpos] = false;
	}

	private bool QuestionExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsCurrentLexemOperator(":") && _TBStack[_Stackpos]!.Length == 0)
		{
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			return IncreaseStack(XorExpr, currentTask: nameof(QuestionExpr4), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		if (pos >= end || !IsLexemOperator(pos, TernaryOperators))
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
		_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
		pos++;
		return IncreaseStack(XorExpr, currentTask: nameof(QuestionExpr3), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool QuestionExpr3()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || !IsCurrentLexemOperator(":"))
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		pos++;
		_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
		_TBStack[_Stackpos]?.Add(new(":", pos - 1, pos, container));
		return IncreaseStack(QuestionExpr, currentTask: nameof(QuestionExpr2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool QuestionExpr4()
	{
		if (success)
			return EndWithAddingOrAssigning(true, 1);
		return _SuccessStack[_Stackpos] = false;
	}

	private bool XorExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsCurrentLexemOperator("^^"))
		{
			pos++;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		}
		else
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (_TBStack[_Stackpos] is null || _TBStack[_Stackpos]?.Length == 0)
				_TBStack[_Stackpos] = treeBranch;
			else
				_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			return Default();
		}
		return IncreaseStack(OrExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool EquatedExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsCurrentLexemOperator("is"))
		{
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new("is", pos, pos + 1, container));
			pos++;
			if (pos < end && IsCurrentLexemKeyword(NullString))
			{
				_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1),
					new TreeBranch(NullString, pos, container));
				pos++;
				return Default();
			}
			else
				return IncreaseStack(IsXorExpr, currentTask: "EquatedExpr3", applyCurrentTask: true,
					pos_: pos, applyPos: true, applyCurrentErl: true);
		}
		else if (pos < end && IsLexemOperator(pos, ["==", "!="]))
		{
			if (treeBranch is not null && treeBranch.Name == "Expr" && treeBranch.Length >= 3
				&& treeBranch[^1].Name.AsSpan() is "&" or "|" or "^"
				&& !(treeBranch[^2].EndPos < lexems.Length && lexems[treeBranch[^2].EndPos].String.AsSpan() is ")" or "]"))
			{
				GenerateMessage(0x2009, pos, false, lexems[pos].String, treeBranch[2].Name);
				treeBranch.Name = NullString;
				treeBranch.Elements.Clear();
			}
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
		}
		else
		{
			if (treeBranch is not null && treeBranch.Name == "Expr" && treeBranch.Length >= 3
				&& treeBranch[2].Name.AsSpan() is "&" or "|" or "^"
				&& _TBStack[_Stackpos] is not null && _TBStack[_Stackpos]?.Length >= 2
				&& !(treeBranch.Pos != 0 && lexems[treeBranch.Pos - 1].String.AsSpan() is "(" or "["))
			{
				GenerateMessage(0x2009, pos, false, _TBStack[_Stackpos]![^1].Name, treeBranch[2].Name);
				treeBranch.Name = NullString;
				treeBranch.Elements.Clear();
			}
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		}
		return IncreaseStack(ComparedExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool EquatedExpr3()
	{
		if (success)
		{
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
			else
			{
				_ErLStack[_Stackpos].AddRange(errors ?? []);
				return Default();
			}
		}
		else
		{
			GenerateMessage(0x201C, pos, false);
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1),
				new TreeBranch(NullString, pos, pos + 1, container));
			return Default();
		}
	}

	private bool IsUnaryExpr()
	{
		var isPrefix = false;
		_TBStack[_Stackpos] = new(Pattern, pos, container);
		if (lexems[pos].Type == LexemType.Identifier && lexems[pos].String == "not")
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			isPrefix = true;
		}
		return IncreaseStack(nameof(IsExpr), currentTask: isPrefix ? nameof(UnaryExpr3) : UnaryExpr4,
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool IsExpr()
	{
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		if (IsCurrentLexemKeyword("_"))
		{
			_TBStack[_Stackpos] = new("_", pos, container);
			pos++;
			return Default();
		}
		if (IsCurrentLexemKeyword(NullString))
		{
			_TBStack[_Stackpos] = new(NullString, pos, container);
			pos++;
			return Default();
		}
		return IncreaseStack(nameof(Type), currentTask: nameof(IsExpr2), applyCurrentTask: true,
				currentBranch: new(Pattern, pos, pos + 1, container), assignCurrentBranch: true);
	}

	private bool IsExpr2()
	{
		if (success)
		{
			if (extra is not NStarType NStarType)
				return EndWithError(0x2001, pos, true);
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
			if (lexems[pos].Type != LexemType.Identifier)
				return Default();
			ValidateLocalName(NStarType);
			AppendBranch(Declaration, new(lexems[pos].String, pos, pos + 1, container) { Extra = NStarType });
			pos++;
			return HypernameDeclaration();
		}
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		var isPrefix = false;
		if (IsLexemOperator(pos, [">", "<", ">=", "<="]))
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			isPrefix = true;
		}
		return IncreaseStack(BitwiseXorExpr, currentTask: isPrefix ? nameof(UnaryExpr3) : UnaryExpr4,
			applyCurrentTask: true, pos_: pos, applyPos: true);
	}

	private bool LeftAssociativeOperatorExpr2(String newTask, List<String> operators)
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && lexems[pos].Type == LexemType.Operator && operators.Contains(item: lexems[pos].String))
		{
			if (treeBranch is not null && treeBranch.Name == "Expr" && treeBranch.Length >= 3
				&& !(treeBranch[^2].EndPos < lexems.Length && lexems[treeBranch[^2].EndPos].String.AsSpan() is ")" or "]"))
			{
				if (treeBranch[^1].Name.AsSpan() is "&" or "|" or "^"
					&& lexems[pos].String.AsSpan() is ">=" or "<=" or ">" or "<")
				{
					GenerateMessage(0x2009, pos, false, lexems[pos].String, treeBranch[2].Name);
					treeBranch.Name = NullString;
					treeBranch.Elements.Clear();
				}
				else if (treeBranch[^1].Name.AsSpan() is "+" or "-" or "*" or "/" or "%"
					&& lexems[pos].String.AsSpan() is ">>" or "<<" or ">>>" or "<<<")
					GenerateMessage(0x801F, pos, false, lexems[pos].String, treeBranch[2].Name);
			}
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
		}
		else
		{
			if (treeBranch is not null && treeBranch.Name == "Expr" && treeBranch.Length >= 3
				&& _TBStack[_Stackpos] is not null && _TBStack[_Stackpos]?.Length >= 2
				&& !(treeBranch.Pos != 0 && lexems[treeBranch.Pos - 1].String.AsSpan() is "(" or "["))
			{
				var operatorBranch = _TBStack[_Stackpos]![^1];
				if (treeBranch[2].Name.AsSpan() is "&" or "|" or "^"
					&& _TBStack[_Stackpos]![^1].Name.AsSpan() is ">=" or "<=" or ">" or "<")
				{
					GenerateMessage(0x2009, operatorBranch.Pos, false, operatorBranch.Name, treeBranch[2].Name);
					treeBranch.Name = NullString;
					treeBranch.Elements.Clear();
				}
				else if (treeBranch[2].Name.AsSpan() is "+" or "-" or "*" or "/" or "%"
					&& _TBStack[_Stackpos]![^1].Name.AsSpan() is ">>" or "<<" or ">>>" or "<<<")
					GenerateMessage(0x801F, operatorBranch.Pos, false, _TBStack[_Stackpos]![^1].Name, treeBranch[2].Name);
			}
			if (treeBranch is not null && treeBranch.Name.AsSpan() is "0" or "0n" or "0u" or "0L" or "0uL" or "0LL" or "\"0\""
				&& _TBStack[_Stackpos] is not null && _TBStack[_Stackpos]!.Length != 0
				&& _TBStack[_Stackpos]![^1].Name.AsSpan() is "/" or "%")
				GenerateMessage(0x201F, pos, true);
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		}
		return IncreaseStack(newTask, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool RightAssociativeOperatorExpr2(String newTask, List<String> operators)
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && lexems[pos].Type == LexemType.Operator && operators.Contains(item: lexems[pos].String))
		{
			_TBStack[_Stackpos]?.Insert([treeBranch ?? TreeBranch.DoNotAdd(),
				new(lexems[pos].String, pos, pos + 1, container)]);
			pos++;
		}
		else
			return EndWithAddingOrAssigning(true, 0);
		return IncreaseStack(newTask, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool RangeExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end || !IsCurrentLexemOperator(".."))
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		treeBranch ??= new TreeBranch("1", pos, container);
		_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch);
		_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
		pos++;
		return IncreaseStack(nameof(UnaryExpr), currentTask: nameof(RangeExpr3),
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool RangeExpr3()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (treeBranch is null)
		{
			treeBranch = new(nameof(Index), [new("1", pos, container), new("^", pos, container)]);
			errors = null;
		}
		_TBStack[_Stackpos]?.Name = nameof(Range);
		return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
	}

	private bool UnaryExpr()
	{
		var isPrefix = false;
		_TBStack[_Stackpos] = new("Expr", pos, container);
		if (lexems[pos].Type == LexemType.Operator
			&& lexems[pos].String.Length == 1 && lexems[pos].String[0] is '+' or '-' or '!' or '~')
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			isPrefix = true;
		}
		return IncreaseStack(nameof(UnaryExpr2), currentTask: isPrefix ? nameof(UnaryExpr3) : UnaryExpr4,
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool UnaryExpr2()
	{
		var isPrefix = false;
		_TBStack[_Stackpos] = new("Expr", pos, container);
		if (lexems[pos].Type == LexemType.Operator && lexems[pos].String.AsSpan() is "ln" or "#" or "$")
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			return IncreaseStack(nameof(UnaryExpr2), currentTask: nameof(UnaryExpr3), pos_: pos, applyPos: true,
				applyCurrentTask: true);
		}
		else if (lexems[pos].Type == LexemType.Operator && MultiCharUnaryOperators.Contains(lexems[pos].String.ToString()))
		{
			_TBStack[_Stackpos]?.Add(new(lexems[pos].String, pos, pos + 1, container));
			pos++;
			if (lexems[pos - 1].String == "^")
				_TBStack[_Stackpos]?.Name = "Index";
			isPrefix = true;
		}
		else if (IsLexemOperator(pos, ["++", "--"]))
			GenerateMessage(0x2039, pos++, true);
		return IncreaseStack(PrefixExpr, currentTask: isPrefix ? nameof(UnaryExpr3) : UnaryExpr4,
			pos_: pos, applyPos: true, applyCurrentTask: true);
	}

	private bool UnaryExpr3()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
		return Default();
	}

	private bool PrefixExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos < end && IsLexemOperator(pos, ["++", "--", "!", "!!"]))
		{
			pos++;
			_TBStack[_Stackpos]?.Insert(Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1), treeBranch ?? TreeBranch.DoNotAdd());
			_TBStack[_Stackpos]?.Add(new(lexems[pos - 1].String == "!" ? "postfix !" : lexems[pos - 1].String,
				pos - 1, pos, container));
		}
		else
			return EndWithAddingOrAssigning(true, Max(0, (_TBStack[_Stackpos]?.Length ?? 0) - 1));
		_PosStack[_Stackpos] = pos;
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		return Default();
	}

	private bool PostfixExpr2_3(string newTask, string currentTask) =>
		PostfixExpr2_3(String.ReturnOrConstruct(newTask), String.ReturnOrConstruct(currentTask));

	private bool PostfixExpr2_3(String newTask, String currentTask)
	{
		if (!success)
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			return IncreaseStack(newTask, currentTask: currentTask, applyCurrentTask: true);
		}
		if (treeBranch is not null && treeBranch.Name == nameof(Hypername) && treeBranch.Length == 1
			&& (!WordRegex().IsMatch(treeBranch[0].Name.AsSpan())
			|| BasicExprKeywordsAndOperators.Contains(treeBranch[0].Name.ToString())
			&& (treeBranch[0].Name != "List" || treeBranch[0].Length != 0 || IsCurrentLexemOperator("=>"))
			|| treeBranch[0].Length != 0))
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			_TBStack[_Stackpos] = treeBranch[0];
			return Default();
		}
		else
			return EndWithAssigning(true);
	}

	private bool Hypername()
	{
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		if (IsLexemKeyword(pos, ["ref", "out"]))
		{
			pos++;
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
			return IncreaseStack(nameof(Type),
				currentTask: task == HypernameNotCall ? HypernameNotCallType : nameof(HypernameType),
				applyCurrentTask: true, currentBranch: new(nameof(Hypername), pos, container), assignCurrentBranch: true);
		}
		if (IsCurrentLexemKeyword("new"))
		{
			if (task == HypernameNotCall || _TaskStack[_Stackpos - 1] == HypernameClosing
				|| _TaskStack[_Stackpos - 1] == HypernameNotCallClosing)
				return EndWithError(0x2030, pos, true);
			pos++;
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
			if (IsCurrentLexemOther(OpeningRound))
			{
				_TBStack[_Stackpos] ??= new("Hypername", pos - 1, pos, container);
				_TBStack[_Stackpos]?.Add(new("new", pos - 1, pos, container));
				pos++;
				_TBStack[_Stackpos]?.Add(new("ConstructorCall", pos - 1, pos, container));
				return IncreaseStack("List", currentTask: nameof(HypernameCall), pos_: pos, applyPos: true,
					applyCurrentTask: true, applyCurrentErl: success);
			}
			return IncreaseStack(nameof(TypeConstraints.NotAbstract), currentTask: nameof(HypernameNew),
				applyCurrentTask: true, currentBranch: new(nameof(Hypername), pos, container), assignCurrentBranch: true);
		}
		else if (IsLexemKeyword(pos, ["const", "using"]))
		{
			string? newTask;
			if (lexems[pos].String == "const")
				newTask = task == HypernameNotCall ? "HypernameNotCallConstType" : "HypernameConstType";
			else
				newTask = task == HypernameNotCall ? "HypernameNotCallUsingType" : "HypernameUsingType";
			pos++;
			if (pos + 1 < end && lexems[pos].Type == LexemType.Identifier && IsLexemOperator(pos + 1, "="))
			{
				_PosStack[_Stackpos] = pos;
				_TaskStack[_Stackpos] = newTask;
				_TBStack[_Stackpos] = new(nameof(Hypername), pos, container);
				_ExtraStack[_Stackpos] = GetPrimitiveType("var");
				_TBStack[_Stackpos + 1] = new("type", pos, container)
				{
					Extra = _ExtraStack[_Stackpos]
				};
				_SuccessStack[_Stackpos + 1] = true;
				return true;
			}
			return IncreaseStack(nameof(Type), currentTask: newTask, applyCurrentTask: true,
				currentBranch: new(nameof(Hypername), pos, container), assignCurrentBranch: true);
		}
		if (pos >= 1 && IsLexemOperator(pos - 1, "."))
		{
			_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(HypernameType));
			return true;
		}
		return IncreaseStack(nameof(Type),
			currentTask: task == HypernameNotCall ? HypernameNotCallType : nameof(HypernameType),
			applyCurrentTask: true, currentBranch: new(nameof(Hypername), pos, container), assignCurrentBranch: true);
	}

	private bool HypernameNew()
	{
		if (!success || extra is not NStarType)
		{
			if (errors is not null)
				_ErLStack[_Stackpos].AddRange(errors);
			return Default();
		}
		_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		_TBStack[_Stackpos]![^1].Name = "new type";
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (!IsCurrentLexemOther(OpeningRound))
			return EndWithError(0x200A, pos, true);
		pos++;
		_TBStack[_Stackpos]?.Add(new("ConstructorCall", pos - 1, pos, container));
		if (_TBStack[_Stackpos - 1] is not null && _TBStack[_Stackpos - 1]!.Name == DeclarationAssignment
			&& _TBStack[_Stackpos - 1]!.Length == 2 && _TBStack[_Stackpos - 1]![1].Name == "="
			&& _TBStack[_Stackpos - 1]![0] is var targetBranch && targetBranch.Name == Declaration && targetBranch.Length == 2
			&& targetBranch[0].Name == "type" && targetBranch[0].Extra is NStarType VarNStarType
			&& (VarNStarType.MainType.TryPeek(out var block) && block.BlockType == BlockType.Primitive && block.Name == "var"
			? extra : targetBranch[0].Extra) is NStarType DictionaryNStarType
			&& DictionaryNStarType.MainType.Equals(DictionaryBlockStack)
			&& C.UserDefinedConstants.TryGetValue(targetBranch[1].Container, out var containerConstants)
			&& containerConstants.TryGetValue(targetBranch[1].Name, out var constant)
			&& constant.NStarType.Equals(VarNStarType) && DictionaryNStarType.ExtraTypes.Length == 2
			&& DictionaryNStarType.ExtraTypes[1].Name == "type"
			&& DictionaryNStarType.ExtraTypes[1].Extra is NStarType && pos < end)
		{
			constant.NStarType = DictionaryNStarType;
			C.UserDefinedConstants[targetBranch[1].Container][targetBranch[1].Name] = constant;
			SkipSemicolonsAndNewLines();
			return IncreaseStack(nameof(DictionaryExpr), currentTask: nameof(HypernameCall), pos_: pos, applyPos: true,
				applyCurrentTask: true, applyCurrentErl: success);
		}
		return IncreaseStack("List", currentTask: nameof(HypernameCall), pos_: pos, applyPos: true,
			applyCurrentTask: true, applyCurrentErl: success);
	}

	private bool HypernameConstOrUsingType(DeclarationWay way)
	{
		if (!success || extra is not NStarType NStarType)
			return EndWithError(0x2001, pos, true);
		_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		if (lexems[pos].Type != LexemType.Identifier)
			return EndWithError(0x2001, pos, true);
		ValidateOpenName();
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		AppendBranch(Declaration, new(lexems[pos].String, pos, pos + 1, container) { Extra = NStarType });
		pos++;
		if (!IsCurrentLexemOperator("="))
		{
			GenerateMessage(0x203D, pos, true);
			return EndWithEmpty();
		}
		return HypernameDeclaration(way);
	}

	private bool HypernameType()
	{
		if (success)
		{
			if (extra is not NStarType NStarType)
				return EndWithError(0x2001, pos, true);
			if (NStarType.Equals(WrongVarType))
			{
				_ErLStack[_Stackpos].AddRange(errors ?? []);
				return _SuccessStack[_Stackpos] = false;
			}
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
			if (NStarType.MainType.Equals(RecursiveBlockStack) && NStarType.ExtraTypes.Length == 1
				&& C.TempTypes.TryGetValue(container, out var containerTempTypes)
				&& C.Variables.TryGetValue(container, out _)
				&& containerTempTypes.Find(x => pos >= x.StartPos && x.EndPos < 0) is var tempType && tempType.Name is not null)
			{
				_ErLStack[_Stackpos].AddRange(errors ?? []);
				AppendBranch(Declaration, new(tempType.Name, pos, pos + 1, container) { Extra = NStarType });
				return HypernameDeclaration();
			}
			if (lexems[pos].Type == LexemType.Identifier)
			{
				_ErLStack[_Stackpos].AddRange(errors ?? []);
				ValidateLocalName(NStarType);
				AppendBranch(Declaration, new(lexems[pos].String, pos, pos + 1, container) { Extra = NStarType });
				pos++;
				return HypernameDeclaration();
			}
			if (IsCurrentLexemOperator("."))
				return IncreaseStack(task == HypernameNotCallType ? HypernameNotCall : nameof(Hypername),
					currentTask: task == HypernameNotCallType ? HypernameNotCallClosing : HypernameClosing,
					pos_: pos + 1, applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
					currentBranch: new(".", pos, container), addCurrentBranch: true);
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			if (NStarType.MainType.Length == 1 && !NStarType.MainType.Peek().Name.Contains(item: ' ')
				&& NStarType.ExtraTypes.Length == 0)
			{
				if (!(NStarType.MainType.TryPeek(out var block) && C.UserDefinedConstantExists(container, block.Name,
					out var constant, out _, out _) && constant.HasValue && constant.Value.DefaultValue is not null))
					_TBStack[_Stackpos]?[0] = new(block.Name, treeBranch?.Pos ?? -1, treeBranch?.Container ?? []);
				else if (constant.Value.DefaultValue.Name == "Expr" && constant.Value.DefaultValue.Length == 1)
					_TBStack[_Stackpos]?[0] = new TreeBranch("Expr", constant.Value.DefaultValue, container);
				else
					_TBStack[_Stackpos]?[0] = constant.Value.DefaultValue;
			}
			return HypernameBracketsAndDot();
		}
		errors?.Clear();
		var @ref = false;
		if (IsLexemKeyword(pos, ["ref", "out"]))
		{
			pos++;
			@ref = true;
			if (pos >= end)
				return _SuccessStack[_Stackpos] = false;
		}
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		if (lexems[pos].Type == LexemType.Identifier)
		{
			TreeBranch? newBranch;
			if (!(C.UserDefinedConstantExists(container, lexems[pos].String, out var constant, out _, out _)
				&& constant.HasValue && constant.Value.DefaultValue is not null))
				newBranch = new(lexems[pos].String, pos, pos + 1, container);
			else if (constant.Value.DefaultValue.Name == "Expr" && constant.Value.DefaultValue.Length == 1)
				newBranch = new TreeBranch("Expr", constant.Value.DefaultValue, container);
			else
				newBranch = constant.Value.DefaultValue;
			AppendBranch(nameof(Hypername), !@ref ? newBranch : new(lexems[pos - 1].String, newBranch));
			pos++;
			return HypernameBracketsAndDot();
		}
		if (_TaskStack[_Stackpos - 1].AsSpan() is not HypernameClosing and not HypernameNotCallClosing)
			return IncreaseStack(nameof(BasicExpr), currentTask: nameof(HypernameBasicExpr), applyCurrentTask: true);
		return EndWithError(0x2001, pos, true);
	}

	private bool HypernameBasicExpr()
	{
		if (success)
			AppendBranch(nameof(Hypername));
		else
		{
			_TBStack[_Stackpos] = null;
			return IsCurrentLexemOther(ClosingRound) ? Default() : EndWithError(0x2012, pos, true);
		}
		return HypernameBracketsAndDot();
	}

	private bool HypernameCall()
	{
		if (success)
			_TBStack[_Stackpos]?[^1].AddRange(treeBranch?.Elements ?? []);
		CloseTempTypes();
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOther(ClosingRound))
			pos++;
		else
			return EndWithError(0x200B, pos, true);
		return HypernameBracketsAndDot();
	}

	private bool HypernameIndexes()
	{
		if (success)
		{
			if (treeBranch is not null && treeBranch.Name == Indexes && treeBranch.Length != 0)
				_TBStack[_Stackpos]?[^1].AddRange(treeBranch.Elements);
		}
		else
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOther(ClosingSquare))
			pos++;
		else
			return EndWithError(0x200D, pos, true);
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOther(OpeningRound))
		{
			if (task != HypernameNotCallIndexes)
			{
				pos++;
				_TBStack[_Stackpos]?.Add(new("Call", pos - 1, pos, container));
				return IncreaseStack("List", currentTask: task == HypernameNotCallIndexes ? "HypernameNotCallCall"
					: nameof(HypernameCall), pos_: pos, applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
			}
			else
				return _SuccessStack[_Stackpos] = false;
		}
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOperator("."))
			return IncreaseStack(task == HypernameNotCallIndexes ? HypernameNotCall : nameof(Hypername),
				currentTask: task == HypernameNotCallIndexes ? HypernameNotCallClosing : HypernameClosing,
				pos_: pos + 1, applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
				currentBranch: new(".", pos, container), addCurrentBranch: true);
		else
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			return Default();
		}
	}

	private bool HypernameClosing_BasicExpr4()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		else if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else
			return EndWithAdding(true);
	}

	private enum DeclarationWay : byte
	{
		Basic,
		Const,
		Using,
	}

	private bool HypernameDeclaration(DeclarationWay way = DeclarationWay.Basic)
	{
		if (extra is not NStarType NStarType)
			return Default();
		if (way == DeclarationWay.Const)
		{
			if (!C.UserDefinedConstants.TryGetValue(container, out var containerConstants))
			{
				containerConstants = [];
				C.UserDefinedConstants.Add(container, containerConstants);
			}
			containerConstants[lexems[pos - 1].String] = new(NStarType, ConstantAttributes.None, null!);
			return Default();
		}
		else
		{
			if (!C.Variables.TryGetValue(container, out var containerVariables))
			{
				containerVariables = [];
				C.Variables.Add(container, containerVariables);
			}
			containerVariables[lexems[pos - 1].String] = (NStarType, way == DeclarationWay.Using);
			return Default();
		}
	}

	private bool HypernameBracketsAndDot()
	{
		if (pos >= end)
		{
			if (success)
				_ErLStack[_Stackpos].AddRange(errors ?? []);
			return Default();
		}
		else if (IsCurrentLexemOther(OpeningRound))
		{
			if (task.StartsWith(HypernameNotCall))
				return _SuccessStack[_Stackpos] = false;
			pos++;
			_TBStack[_Stackpos]?.Add(new("Call", pos - 1, pos, container));
			return IncreaseStack("List", currentTask: nameof(HypernameCall), pos_: pos, applyPos: true,
				applyCurrentTask: true, applyCurrentErl: success);
		}
		else if (IsCurrentLexemOther(OpeningSquare))
		{
			pos++;
			_TBStack[_Stackpos]?.Add(new(Indexes, pos - 1, pos, container));
			return IncreaseStack(Indexes,
				currentTask: task.StartsWith(HypernameNotCall) ? HypernameNotCallIndexes : nameof(HypernameIndexes),
				pos_: pos, applyPos: true, applyCurrentTask: true, applyCurrentErl: success);
		}
		else if (IsCurrentLexemOperator("."))
		{
			if (_TBStack[_Stackpos] is not null && _Stackpos != 0 && _TaskStack[_Stackpos - 1] == HypernameClosing
				&& _TBStack[_Stackpos - 1] is not null && _TBStack[_Stackpos - 1]!.Name.AsSpan() is nameof(Hypername) or "Expr"
				&& _TBStack[_Stackpos - 1]!.Length >= 2 && _TBStack[_Stackpos - 1]![^1].Name == ".")
			{
				_PosStack[_Stackpos] = ++pos;
				_TaskStack[_Stackpos] = task.StartsWith(HypernameNotCall) ? HypernameNotCall : nameof(Hypername);
				_TBStack[_Stackpos - 1]?.Add(_TBStack[_Stackpos]!);
				_TBStack[_Stackpos - 1] = new(nameof(Hypername), _TBStack[_Stackpos - 1]!);
				_TBStack[_Stackpos - 1]?.Add(new(".", pos - 1, container));
				_TBStack[_Stackpos] = null;
				_SuccessStack[_Stackpos + 1] = false;
				return true;
			}
			else if (_TBStack[_Stackpos] is not null && _Stackpos != 0 && _TBStack[_Stackpos]!.Name == nameof(Hypername)
				&& _TBStack[_Stackpos]!.Length >= 2 && _TBStack[_Stackpos]![^1].Name == "Call")
			{
				_TBStack[_Stackpos] = new(nameof(Hypername), _TBStack[_Stackpos]!);
			}
			return IncreaseStack(task.StartsWith(HypernameNotCall) ? HypernameNotCall : nameof(Hypername),
				currentTask: task.StartsWith(HypernameNotCall) ? HypernameNotCallClosing : HypernameClosing,
				pos_: pos + 1, applyPos: true, applyCurrentTask: true, applyCurrentErl: success,
				currentBranch: new(".", pos, container), addCurrentBranch: true);
		}
		else
		{
			if (success)
				_ErLStack[_Stackpos].AddRange(errors ?? []);
			return Default();
		}
	}

	private bool Indexes2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOperator(","))
		{
			pos++;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
		}
		else
			return EndWithAdding(true);
		return IncreaseStack(LambdaExpr, pos_: pos, applyPos: true, applyCurrentErl: true);
	}

	private bool Type()
	{
		var constraints = task.AsSpan() switch
		{
			nameof(TypeConstraints.BaseClassOrInterface) => TypeConstraints.BaseClassOrInterface,
			nameof(TypeConstraints.BaseInterface) => TypeConstraints.BaseInterface,
			nameof(TypeConstraints.NotAbstract) => TypeConstraints.NotAbstract,
			nameof(TypeConstraints.EnumType) => TypeConstraints.EnumType,
			nameof(TypeConstraints.Attribute) => TypeConstraints.Attribute,
			_ => TypeConstraints.None,
		};
		NStarType NStarType;
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemKeyword(NullString))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			pos++;
			return TypeSingularTuple(NStarType);
		}
		else if (lexems[pos].Type == LexemType.Identifier || IsCurrentLexemOther(OpeningSquare))
			return IdentifierType(constraints);
		else if (CheckBlockToJump(nameof(Class)))
		{
			_TBStack[_Stackpos] = new(nameof(Class), new(blocksToJump[blocksToJumpPos].Name, pos, pos + 1, container));
			var oldPos = pos;
			pos = blocksToJump[blocksToJumpPos].End;
			var unnamedIndex = (container.Length == 0) ? globalUnnamedIndex : container.Peek().UnnamedIndex;
			if (!(C.UnnamedTypeStartIndexes.TryGetValue(container, out var containerStartIndexes)
				&& containerStartIndexes.Find(x => int.TryParse(x[1..].AsSpan(), out var otherUnnamedIndex)
				&& otherUnnamedIndex == unnamedIndex) is var startIndex && startIndex is not null
				&& C.UserDefinedTypes.TryGetValue((container, startIndex), out var userDefinedType)))
				return _SuccessStack[_Stackpos] = false;
			else if (CheckClassSubordination())
			{
				blocksToJump[blocksToJumpPos].Name.Replace(startIndex);
				var savedContainer = container;
				SubscribeToChanges(startIndex, savedContainer);
				var result = CheckColonAndAddTask(nameof(TypeConstraints.BaseClassOrInterface),
					nameof(TypeClass), BlockType.Class);
				_BTJPStack[_Stackpos] = ++blocksToJumpPos;
				return result;
			}
			else
			{
				_BTJPStack[_Stackpos] = ++blocksToJumpPos;
				return TypeSingularTuple(new(new(new Block(BlockType.Other, nameof(Class), 1)),
					new([new TreeBranch(nameof(Class), oldPos, pos, container) { Extra = userDefinedType }])));
			}
		}
		else if (!IsCurrentLexemOther(OpeningRound))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2014, pos, false);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IdentifierType(constraints))
			return true;
		else if (constraints == TypeConstraints.None)
			return TupleType();
		else
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2015, pos, false);
			return _SuccessStack[_Stackpos] = false;
		}
	}

	private bool IdentifierType(TypeConstraints constraints = TypeConstraints.None)
	{
		String namespace_ = [], outerClass = [];
		Stack<Block> localContainer = [];
		bool result, ioContext = false;
		if (lexems[pos].Type == LexemType.Identifier && lexems[pos].String == nameof(FunctionAttributes.IO))
		{
			if (ioContexts[^1])
			{
				pos++;
				ioContext = true;
			}
			else
			{
				var NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x901E, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
		}
		while (IdentifierTypeIteration(constraints, localContainer, ioContext, ref namespace_, ref outerClass, out result)) ;
		return result;
	}

	private bool IdentifierTypeIteration(TypeConstraints constraints, Stack<Block> container, bool ioContext,
		ref String @namespace, ref String outerClass, out bool outerResult)
	{
		var s = lexems[pos].String;
		if (constraints == TypeConstraints.Attribute && !s.EndsWith(nameof(Attribute)))
			s = s.Concat(nameof(Attribute));
		var mainContainer = this.container;
		BlockStack innerContainer = [], innerUserDefinedContainer;
		Type? netType = null;
		NStarType NStarType;
		BranchCollection typeParts = [];
		if (PrimitiveType(constraints, s) is bool b)
		{
			outerResult = b;
			return false;
		}
		var joinedNamespace = String.Join(String.ReturnOrConstruct("."), container.ToList().Convert(X => X.Name));
		if (C.ExtraTypeExists(new(container), s, out var @class) || container.Length == 0
			&& CheckContainer(mainContainer, stack => C.ExtraTypeExists(stack, s, out @class), out innerContainer))
		{
			return ExtraType(constraints, container, s, innerContainer, @class, out outerResult);
		}
		else if (Namespaces.Contains(@namespace.Length == 0 ? s.ToString() : @namespace + "." + s)
			|| C.UserDefinedNamespaces.Contains(@namespace.Length == 0 ? s.ToString() : @namespace + "." + s)
			|| ioContext && (IONamespaces.Contains(@namespace.Length == 0 ? s.ToString() : @namespace + "." + s)
			|| ImportedNamespaces.Contains(@namespace.Length == 0 ? s : @namespace + "." + s)))
		{
			_PosStack[_Stackpos] = ++pos;
			if (pos >= end)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos - 1, new(container)) { Extra = NStarType };
				GenerateUnexpectedEndOfTypeError(ref errors);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (IsCurrentLexemOperator("."))
			{
				container.Push(new(BlockType.Namespace, s, 1));
				@namespace = @namespace.Length == 0 ? s : @namespace + "." + s;
				_PosStack[_Stackpos] = ++pos;
				outerResult = false;
				return true;
			}
			else
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos - 1, new(container)) { Extra = NStarType };
				GenerateMessage(0x2020, pos, false);
			}
		}
		else if (container.Length == 0 && PrimitiveTypes.ContainsKey(s))
		{
			if (constraints == TypeConstraints.BaseClassOrInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2015, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.BaseInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2036, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.Attribute)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x204E, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (!ioContext && s == nameof(DateTime))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x9019, pos, false, nameof(DateTime));
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (typeDepth != 0 && s == "var")
			{
				NStarType = WrongVarType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2022, pos, false);
				_SuccessStack[_Stackpos] = true;
				outerResult = false;
				return false;
			}
			_PosStack[_Stackpos] = ++pos;
			NStarType = (new(container.ToList().Append(new(BlockType.Primitive, s, 1))), NoBranches);
			if (!(typeDepth != 0 && s == RecursiveTypeName && pos < end && lexems[pos].Type == LexemType.Identifier))
			{
				outerResult = TypeSingularTuple(NStarType);
				return false;
			}
			pos++;
			if (!C.TempTypes.TryGetValue(mainContainer, out var containerTempTypes))
			{
				containerTempTypes = [];
				C.TempTypes.Add(mainContainer, containerTempTypes);
			}
			if (!C.Variables.TryGetValue(mainContainer, out var containerVariables))
			{
				containerVariables = [];
				C.Variables.Add(mainContainer, containerVariables);
			}
			var name = lexems[pos - 1].String;
			containerVariables[name] = (RecursiveType, false);
			if (!containerTempTypes.Any(x => x.Name == name && (x.StartPos == pos || x.EndPos == -1)))
			{
				_PosStack[_Stackpos] = pos;
				containerTempTypes.Add(new(name, TypeAttributes.None, NullType, pos, -1));
			}
			if (pos >= end || !IsCurrentLexemOperator(":"))
			{
				outerResult = TypeSingularTuple(NStarType);
				return false;
			}
			pos++;
			typeChainTemplate.Add([new(false, RecursiveType, [])]);
			collectionTypes.Add(AssociativeArray);
			outerResult = IncreaseStack(nameof(TypeChain), currentTask: nameof(IdentifierType2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
				currentExtra: (new Stack<Block>(NStarType.MainType), typeParts));
			return false;
		}
		else if (IsValidType(@namespace, out var namespace2) && netType is not null)
		{
			var (flowControl, value) = RegularType(namespace2, ref @namespace, out outerResult, out NStarType);
			if (!flowControl)
				return value;
		}
		else if ((Interfaces.TryGetValue((@namespace, s), out var @interface) || @namespace.Length == 0
			&& C.ExplicitlyConnectedNamespaces.FindIndex(x => Interfaces.TryGetValue((x, s), out @interface)) >= 0)
			&& @interface.DotNetType is not null)
		{
			netType = @interface.DotNetType;
			var (flowControl, value) = RegularType(namespace2, ref @namespace, out outerResult, out NStarType);
			if (!flowControl)
				return value;
		}
		else if (IsExtendedType(@namespace, out var value))
		{
			var (Restrictions, Attributes) = value;
			if (constraints == TypeConstraints.BaseClassOrInterface
				&& !IsValidBaseClass(Attributes) && !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2015, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.BaseInterface
				&& !IsValidInterface(Attributes) && !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2036, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			NStarType = (new(innerContainer.ToList().Append(new(s.AsSpan() is nameof(Action) or nameof(Func<>)
				? BlockType.Delegate : BlockType.Class, s, 1))), NoBranches);
			if (constraints == TypeConstraints.Attribute
				&& !((IsValidBaseClass(Attributes) || pos + 1 < end && IsLexemOperator(pos + 1, "."))
				&& C.IsEqualOrDerivedBlockStack(NStarType.MainType, AttributeType.MainType)))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x204E, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.NotAbstract
				&& (Attributes & TypeAttributes.Delegate) is not (0 or TypeAttributes.Sealed
				or TypeAttributes.Struct or TypeAttributes.Enum))
				GenerateMessage(0x2024, pos, false, NStarType.ToString());
			_PosStack[_Stackpos] = ++pos;
			if (Restrictions.Length == 0)
			{
				outerResult = TypeSingularTuple(NStarType);
				return false;
			}
			if (pos >= end)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos - 1, new(container)) { Extra = NStarType };
				GenerateUnexpectedEndOfTypeError(ref errors);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (IsCurrentLexemOther(OpeningSquare))
				_PosStack[_Stackpos] = ++pos;
			else
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x200C, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			typeChainTemplate.Add(Restrictions);
			collectionTypes.Add(AssociativeArray);
			innerContainer = NStarType.MainType;
			outerResult = IncreaseStack(nameof(TypeChain), currentTask: nameof(IdentifierType2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
				currentExtra: (new Stack<Block>(innerContainer), typeParts));
			return false;
		}
		else if (IsUserDefinedType(out var value2))
		{
			var (_, Attributes, BaseType, _) = value2;
			if (constraints == TypeConstraints.BaseClassOrInterface
				&& !IsValidBaseClass(Attributes) && !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2015, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.BaseInterface
				&& !IsValidInterface(Attributes) && !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2036, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints is TypeConstraints.EnumType && (Attributes & TypeAttributes.Delegate) == TypeAttributes.Enum
				&& !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x203F, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			if ((Attributes & TypeAttributes.Delegate) == TypeAttributes.Enum)
				NStarType = BaseType[0];
			else if ((Attributes & TypeAttributes.Delegate) == TypeAttributes.Interface)
				NStarType = (new(innerUserDefinedContainer.ToList().Append(new(BlockType.Interface, s, 1))), NoBranches);
			else
				NStarType = (new(innerUserDefinedContainer.ToList().Append(new(BlockType.Class, s, 1))), NoBranches);
			if (constraints == TypeConstraints.Attribute
				&& !((IsValidBaseClass(Attributes) || pos + 1 < end && IsLexemOperator(pos + 1, "."))
				&& C.IsEqualOrDerivedBlockStack(NStarType.MainType, AttributeType.MainType)))
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x204E, pos, false);
				outerResult = _SuccessStack[_Stackpos] = false;
				return false;
			}
			else if (constraints == TypeConstraints.NotAbstract
				&& (Attributes & TypeAttributes.Delegate) == TypeAttributes.Static
				&& !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
				GenerateMessage(0x2024, pos, false, NStarType);
			else if (constraints == TypeConstraints.NotAbstract
				&& (Attributes & TypeAttributes.Delegate) is not (0 or TypeAttributes.Sealed
				or TypeAttributes.Struct or TypeAttributes.Enum) && !(pos + 1 < end && IsLexemOperator(pos + 1, ".")))
				GenerateMessage(0x2023, pos, false, NStarType);
			_PosStack[_Stackpos] = ++pos;
			if (pos < end && IsCurrentLexemOperator("."))
			{
				container.Push(new(BlockType.Class, s, 1));
				outerClass = outerClass.Length == 0 ? s : outerClass + "." + s;
				_PosStack[_Stackpos] = ++pos;
				outerResult = false;
				return true;
			}
			if (pos < end && IsCurrentLexemOther(OpeningSquare))
			{
				_PosStack[_Stackpos] = ++pos;
				typeChainTemplate.Add([new(true, ObjectType, [])]);
				collectionTypes.Add(AssociativeArray);
				innerContainer = NStarType.MainType;
				outerResult = IncreaseStack(nameof(TypeChain), currentTask: nameof(IdentifierType2), pos_: pos,
					applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
					currentExtra: (new Stack<Block>(innerContainer), typeParts));
				return false;
			}
			if ((Attributes & TypeAttributes.Delegate) != TypeAttributes.Enum)
				NStarType = (new(innerUserDefinedContainer.ToList()
					.Append(new((value2.Attributes & TypeAttributes.Delegate) switch
					{
						TypeAttributes.None or TypeAttributes.Sealed or TypeAttributes.Abstract
							or TypeAttributes.Static => BlockType.Class,
						TypeAttributes.Struct => BlockType.Struct,
						TypeAttributes.Enum => BlockType.Enum,
						TypeAttributes.Interface => BlockType.Interface,
						TypeAttributes.Delegate => BlockType.Delegate,
						_ => throw new InvalidOperationException(),
					}, s, 1))), NoBranches);
			outerResult = TypeSingularTuple(NStarType);
			return false;
		}
		else if (WrongType(container, s, joinedNamespace, ref netType, out NStarType, out outerResult))
			return false;
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, new(container)) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			outerResult = _SuccessStack[_Stackpos] = false;
			return false;
		}
		else if (IsCurrentLexemOther(OpeningSquare))
			_PosStack[_Stackpos] = ++pos;
		else
		{
			if (s != nameof(Dictionary<,>))
			{
				outerResult = Default();
				return false;
			}
			NStarType = NullType;
			GenerateMessage(0x200C, pos, false);
			outerResult = TypeSingularTuple(NStarType);
			return false;
		}
		ExtendedRestrictions template = [];
		typeParts = [];
		var genericArguments = netType!.GetGenericArguments();
		for (var i = 0; i < genericArguments.Length; i++)
			template.Add(new(false, RecursiveType, genericArguments[i].Name));
		typeChainTemplate.Add(template);
		collectionTypes.Add(AssociativeArray);
		container = new(NStarType.MainType);
		outerResult = IncreaseStack(nameof(TypeChain), currentTask: nameof(IdentifierType2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
			currentExtra: (container, typeParts));
		return false;
		(bool flowControl, bool value) RegularType(String namespace2, ref String @namespace, out bool outerResult, out NStarType NStarType)
		{
			BlockType blockType;
			if (typeof(Delegate).IsAssignableFrom(netType))
				blockType = BlockType.Delegate;
			else if (netType.IsInterface)
				blockType = BlockType.Interface;
			else if (netType.IsClass)
				blockType = BlockType.Class;
			else if (netType.IsValueType)
				blockType = BlockType.Struct;
			else
				throw new InvalidOperationException();
			NStarType = (new((container.Length != 0 ? container
				: new(namespace2.Split('.').Convert(x => new Block(BlockType.Namespace, x, 1))))
				.Append(new(blockType, s, 1))), NoBranches);
			if (constraints == TypeConstraints.BaseClassOrInterface
				&& (!netType.IsClass && !netType.IsInterface || netType.IsSealed))
			{
				NStarType = NullType;
				GenerateMessage(0x2015, pos, false);
			}
			else if (constraints == TypeConstraints.BaseInterface && !netType.IsInterface)
			{
				NStarType = NullType;
				GenerateMessage(0x2036, pos, false);
			}
			else if (constraints == TypeConstraints.NotAbstract && netType.IsAbstract)
			{
				NStarType = NullType;
				GenerateMessage(0x2023, pos, false, NStarType.ToString());
			}
			else if (constraints == TypeConstraints.Attribute && !typeof(Attribute).IsAssignableFrom(netType))
			{
				NStarType = NullType;
				GenerateMessage(0x204E, pos, false, NStarType.ToString());
			}
			_PosStack[_Stackpos] = ++pos;
			if (IsCurrentLexemOperator("."))
			{
				container.Push(new(NStarType.MainType.Peek().BlockType, s, 1));
				@namespace = @namespace.Length == 0 ? s : @namespace + "." + s;
				_PosStack[_Stackpos] = ++pos;
				outerResult = false;
				return (flowControl: false, value: true);
			}
			if (netType.GetGenericArguments().Length == 0)
			{
				outerResult = TypeSingularTuple(NStarType);
				return (flowControl: false, value: false);
			}
			outerResult = default;
			return (flowControl: true, value: default);
		}
		bool IsValidType(String @namespace, out String namespace2)
		{
			namespace2 = @namespace;
			if (ExtraTypes.TryGetValue((@namespace, s), out netType))
				return true;
			if (ioContext && ImportedTypes.TryGetValue((@namespace, s), out netType))
				return true;
			if (ioContext && IOTypes.TryGetValue((@namespace, s), out netType))
				return true;
			if (@namespace.Length != 0)
				return false;
			foreach (var x in C.ExplicitlyConnectedNamespaces)
			{
				if (ExtraTypes.TryGetValue((x, s), out netType))
				{
					namespace2 = x;
					return true;
				}
				if (ioContext && ImportedTypes.TryGetValue((x, s), out netType))
				{
					namespace2 = x;
					return true;
				}
				if (ioContext && IOTypes.TryGetValue((x, s), out netType))
				{
					namespace2 = x;
					return true;
				}
			}
			return false;
		}
		bool IsExtendedType(String @namespace, out (ExtendedRestrictions Restrictions, TypeAttributes Attributes) value)
		{
			innerContainer = new(container);
			if (ExtendedTypes.TryGetValue((innerContainer, s), out value))
				return true;
			if (@namespace.Length != 0)
				return false;
			foreach (var x in C.ExplicitlyConnectedNamespaces)
			{
				innerContainer = new(x.Split('.').Convert(x => new Block(BlockType.Namespace, x, 1)));
				if (ExtendedTypes.TryGetValue((innerContainer, s), out value))
					return true;
			}
			return false;
		}
		bool IsUserDefinedType(out UserDefinedType value)
		{
			innerUserDefinedContainer = new(container);
			if (C.UserDefinedTypes.TryGetValue((innerUserDefinedContainer, s), out value))
				return true;
			if (container.Length != 0)
				return false;
			UserDefinedType value2 = default!;
			if (CheckContainer(mainContainer,
				stack => C.UserDefinedTypes.TryGetValue((stack, s), out value2), out innerUserDefinedContainer))
			{
				value = value2;
				return true;
			}
			return false;
		}
	}

	private bool IdentifierType2()
	{
		typeChainTemplate.RemoveAt(^1);
		collectionTypes.RemoveAt(^1);
		if (!success || extra is not (Stack<Block> innerContainer, BranchCollection types))
		{
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		TransformErrorMessage();
		NStarType NStarType = new(new(innerContainer), types);
		if (NStarType.ExtraTypes.Length == 1 && NStarType.MainType.Equals(RecursiveBlockStack)
			&& _Stackpos >= 3 && _TaskStack[_Stackpos] == nameof(IdentifierType2)
			&& _TaskStack[_Stackpos - 3].AsSpan() is nameof(IdentifierType2) or nameof(TupleType2)
			&& C.TempTypes.TryGetValue(container, out var containerTempTypes)
			&& containerTempTypes.FindLast(x => pos >= x.StartPos && x.EndPos == -1) is var found && found.Name is not null
			&& C.Variables.TryGetValue(container, out var containerVariables)
			&& containerVariables.TryGetValue(found.Name, out var VariableNStarType)
			&& VariableNStarType.Equals(RecursiveType))
		{
			if (NStarType.ExtraTypes.Length == 1 && NStarType.ExtraTypes[0].Name == "type"
				&& NStarType.ExtraTypes[0].Extra is NStarType WrongNStarType
				&& (C.UserDefinedTypes.TryGetValue(SplitType(WrongNStarType.MainType), out var userDefinedType)
				&& (userDefinedType.Attributes & TypeAttributes.Delegate) is TypeAttributes.Sealed or TypeAttributes.Static
				or TypeAttributes.Struct or TypeAttributes.Enum or TypeAttributes.Delegate
				|| WrongNStarType.Equals(ObjectType)
				|| C.TypeExists(SplitType(WrongNStarType.MainType), out var netType)
				&& !(netType.IsClass && !netType.IsSealed || netType.IsInterface)))
			{
				GenerateMessage(0x2038, NStarType.ExtraTypes[0].Pos, true, WrongNStarType);
				NStarType = RecursiveType;
			}
			else
				containerVariables[found.Name] = (new(RecursiveBlockStack, NStarType.ExtraTypes), false);
		}
		return TypeClosing(NStarType);
	}

	private bool? PrimitiveType(TypeConstraints constraints, String s)
	{
		NStarType NStarType;
		if (s.AsSpan() is "short" or "long")
		{
			if (constraints == TypeConstraints.BaseClassOrInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2015, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (constraints == TypeConstraints.BaseInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2036, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			_PosStack[_Stackpos] = ++pos;
			if (pos >= end)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
				GenerateUnexpectedEndOfTypeError(ref errors);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (lexems[pos].Type == LexemType.Identifier && (lexems[pos].String.AsSpan() is CharTypeName or IntTypeName
				|| s == "long" && lexems[pos].String.AsSpan() is "long" or RealTypeName or DecimalTypeName
				or ComplexTypeName or DeccomplexTypeName))
			{
				NStarType = (new([new(BlockType.Primitive, s + " " + lexems[pos].String, 1)]), NoBranches);
				_PosStack[_Stackpos] = ++pos;
				return TypeSingularTuple(NStarType);
			}
			else
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2027, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
		}
		else if (s == "unsigned")
		{
			if (constraints == TypeConstraints.BaseClassOrInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2015, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (constraints == TypeConstraints.BaseInterface)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2036, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			String mediumWord = [];
			_PosStack[_Stackpos] = ++pos;
			if (pos >= end)
			{
				GenerateUnexpectedEndOfTypeError(ref errors);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (lexems[pos].Type == LexemType.Identifier
				&& (lexems[pos].String == "short" || lexems[pos].String == "long"))
			{
				mediumWord = lexems[pos].String + " ";
				_PosStack[_Stackpos] = ++pos;
			}
			if (pos >= end)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
				GenerateUnexpectedEndOfTypeError(ref errors);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (lexems[pos].Type == LexemType.Identifier
				&& (lexems[pos].String == IntTypeName
				|| mediumWord == "long " && lexems[pos].String.AsSpan() is "long" or RealTypeName or DecimalTypeName))
			{
				NStarType = (new([new(BlockType.Primitive, s + " " + mediumWord + lexems[pos].String, 1)]), NoBranches);
				_PosStack[_Stackpos] = ++pos;
				return TypeSingularTuple(NStarType);
			}
			else
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
				GenerateMessage(0x2028, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
		}
		else if (s == "list")
		{
			if (collectionTypes[^1] == "list")
				GenerateMessage(0x8003, pos, false);
			if (constraints == TypeConstraints.BaseClassOrInterface)
			{
				GenerateMessage(0x2015, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (constraints == TypeConstraints.BaseInterface)
			{
				GenerateMessage(0x2036, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			if (pos > 0 && lexems[pos - 1].String == ".")
				return null;
			_PosStack[_Stackpos] = ++pos;
		}
		BranchCollection typeParts = [];
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemOther(OpeningRound))
			_PosStack[_Stackpos] = ++pos;
		else
		{
			if (s != "list")
				return null;
			GenerateMessage(0x200A, pos, false);
			typeDepth++;
			CloseBracket(ref pos, ClosingRound, ref errors, false, end);
			collectionTypes.Add("list");
			return IncreaseStack(nameof(Type), currentTask: nameof(TypeListFail), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (lexems[pos].Type == LexemType.Int)
		{
			_ExtraStack[_Stackpos - 1] = typeParts;
			typeParts.Add(new(lexems[pos].String, 0, []));
			_PosStack[_Stackpos] = ++pos;
		}
		else if (lexems[pos].Type is LexemType.UnsignedInt or LexemType.LongInt or LexemType.UnsignedLongInt
			or LexemType.LongLong or LexemType.UnsignedLongLong or LexemType.Real or LexemType.Complex or LexemType.String)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2017, pos, false);
			if (s != "list")
				return _SuccessStack[_Stackpos] = false;
			_PosStack[_Stackpos] = ++pos;
		}
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemOther(ClosingRound))
		{
			_PosStack[_Stackpos] = ++pos;
			typeDepth++;
			collectionTypes.Add(String.ReturnOrConstruct("list"));
			return IncreaseStack(nameof(Type), currentTask: nameof(TypeList2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		else
			return IncreaseStack(LambdaExpr, currentTask: nameof(TypeList), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool ExtraType(TypeConstraints constraints, Stack<Block> container, String s, BlockStack innerContainer,
		bool @class, out bool outerResult)
	{
		NStarType NStarType;
		if (constraints == TypeConstraints.BaseClassOrInterface && !@class)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x2015, pos, false);
			outerResult = _SuccessStack[_Stackpos] = false;
			return false;
		}
		else if (constraints == TypeConstraints.BaseInterface && !@class)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x2036, pos, false);
			outerResult = _SuccessStack[_Stackpos] = false;
			return false;
		}
		_PosStack[_Stackpos] = ++pos;
		if (pos < end && IsCurrentLexemOperator("."))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x2025, pos, false);
			outerResult = false;
			return false;
		}
		if (@class)
			NStarType = (new(innerContainer.ToList().Append(new(BlockType.Class, s, 1))), NoBranches);
		else
			NStarType = (new(container.ToList().Append(new(BlockType.Extra, s, 1))), NoBranches);
		if (@class && !IsCurrentLexemOther(OpeningSquare))
		{
			GenerateMessage(0x2037, pos, false, NStarType.MainType);
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			outerResult = _SuccessStack[_Stackpos] = false;
			return false;
		}
		outerResult = TypeSingularTuple(NStarType);
		return false;
	}

	private bool WrongType(Stack<Block> container, String s, String @namespace,
		ref Type? netType, out NStarType NStarType, out bool outerResult)
	{
		var fullNamespace = @namespace.Length == 0 ? s : @namespace.Copy().Add('.').AddRange(s);
		if (IsNotImplementedNamespace(fullNamespace) || IsNotImplementedType(@namespace, s))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x202A, pos, false, fullNamespace);
		}
		else if (IsNotImplementedEndOfIdentifier(s, out var s2))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x202B, pos, false, s2);
		}
		else if (IsOutdatedNamespace(fullNamespace, out var useInstead)
			&& useInstead is not null)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x202C, pos, false, fullNamespace, useInstead);
		}
		else if (IsOutdatedType(@namespace, s, out useInstead) && useInstead is not null)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x202D, pos, false, fullNamespace, useInstead);
		}
		else if (IsOutdatedEndOfIdentifier(s, out s2, out useInstead))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x202E, pos, false, s2, useInstead);
		}
		else if (IsReservedNamespace(fullNamespace) || IsReservedType(@namespace, s))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x203A, pos, false, fullNamespace);
		}
		else if (IsReservedEndOfIdentifier(s, out s2))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x203B, pos, false, s2);
		}
		else if (IsIONamespace(fullNamespace))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x9018, pos, false, fullNamespace);
		}
		else if (IsIOType(@namespace, s) || C.ExplicitlyConnectedNamespaces.Exists(x => IsIOType(x, s)))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
			GenerateMessage(0x9019, pos, false, fullNamespace);
		}
		else if (!IsCurrentLexemOther(OpeningSquare))
		{
			if (container.Length == 0)
			{
				NStarType = NullType;
				_ExtraStack[_Stackpos - 1] = NStarType;
				_TBStack[_Stackpos] = new("type", pos, new(container)) { Extra = NStarType };
				GenerateMessage(0x2026, pos, false, fullNamespace);
			}
			else
			{
				pos--;
				NStarType = new(new(container), NoBranches);
				outerResult = TypeSingularTuple(NStarType);
				return false;
			}
		}
		else
		{
			netType = typeof(Dictionary<,>);
			NStarType = (DictionaryBlockStack, NoBranches);
			outerResult = false;
			return false;
		}
		_PosStack[_Stackpos] = ++pos;
		outerResult = false;
		return true;
	}

	private bool TypeList()
	{
		if (!success || treeBranch is null)
		{
			GenerateMessage(0x200E, pos, false);
			return _SuccessStack[_Stackpos] = false;
		}
		var targetBranch = treeBranch.Name.AsSpan() is "Expr" or nameof(Hypername) && treeBranch.Length == 1
			|| treeBranch.Name == Declaration && treeBranch.Length == 2 && treeBranch[0].Name == "type"
			&& treeBranch[0].Extra is NStarType RecursiveNStarType && RecursiveNStarType.MainType.Equals(RecursiveBlockStack)
			&& RecursiveNStarType.ExtraTypes.Length == 1 ? treeBranch[0] : treeBranch;
		if (targetBranch.Length == 0 && targetBranch.Extra is null && PrimitiveTypes.ContainsKey(targetBranch.Name))
		{
			targetBranch.Extra = GetPrimitiveType(targetBranch.Name);
			targetBranch.Name = "type";
		}
		if (!(treeBranch.Extra is null || targetBranch.Extra is NStarType NStarType
			&& TypesAreCompatible(C, NStarType, IntType, out var warning, [], out _, out _) && !warning))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2017, pos, false);
		}
		else if (IsCurrentLexemOther(ClosingRound))
		{
			if (_ExtraStack[_Stackpos - 1] is not BranchCollection typeParts)
				_ExtraStack[_Stackpos - 1] = typeParts = [];
			typeParts.Add(TryParse(targetBranch.Name.AsSpan(), out var value)
				? new(value.ToString(true), targetBranch.Pos, []) : treeBranch);
			_PosStack[_Stackpos] = ++pos;
			if (treeBranch.Length != 0 && targetBranch.Extra is NStarType ReturnNStarType)
				return TypeSingularTuple(ReturnNStarType);
			typeDepth++;
			collectionTypes.Add("list");
			return IncreaseStack(nameof(Type), currentTask: nameof(TypeList2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		else
		{
			if (IsLexemOther(start, OpeningRound))
			{
				_PosStack[_Stackpos] = pos = start;
				return TupleType();
			}
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x200B, pos, false);
		}
		typeDepth++;
		collectionTypes.Add("list");
		CloseBracket(ref pos, ClosingRound, ref errors, false, end);
		return IncreaseStack(nameof(Type), currentTask: nameof(TypeListFail), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
	}

	private bool TypeList2()
	{
		typeDepth--;
		collectionTypes.RemoveAt(^1);
		if (!success || extra is not NStarType InnerNStarType)
		{
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		if (InnerNStarType.Equals(WrongVarType))
		{
			_ErLStack[_Stackpos].AddRange(errors ?? []);
			_ExtraStack[_Stackpos - 1] = WrongVarType;
			_SuccessStack[_Stackpos] = true;
			return false;
		}
		if (_ExtraStack[_Stackpos - 1] is not BranchCollection typeParts)
			typeParts = [];
		NStarType NStarType = new(ListBlockStack,
			[.. typeParts, new("type", pos, container) { Extra = InnerNStarType }]);
		return TypeSingularTuple(NStarType);
	}

	private bool TypeListFail()
	{
		typeDepth--;
		collectionTypes.RemoveAt(^1);
		if (!success || extra is not NStarType InnerNStarType)
		{
			_PosStack[_Stackpos] = pos = start;
			if (IsCurrentLexemOther(OpeningRound))
				return TupleType();
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		if (_ExtraStack[_Stackpos - 1] is not BranchCollection typeParts)
			typeParts = [];
		_ExtraStack[_Stackpos - 1] = new NStarType(ListBlockStack,
			[.. typeParts, new("type", pos, container) { Extra = InnerNStarType }]);
		return Default();
	}

	private bool TupleType()
	{
		_PosStack[_Stackpos] = ++pos;
		typeChainTemplate.Add([new(true, RecursiveType, [])]);
		collectionTypes.Add(TupleName);
		return IncreaseStack(nameof(TypeChain), currentTask: nameof(TupleType2), pos_: pos,
			applyPos: true, applyCurrentTask: true);
	}

	private bool TupleType2()
	{
		NStarType NStarType;
		typeChainTemplate.RemoveAt(^1);
		collectionTypes.RemoveAt(^1);
		if (!success || extra is not BranchCollection innerRestrictions)
			return _SuccessStack[_Stackpos] = false;
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemOther(ClosingRound))
			_PosStack[_Stackpos] = ++pos;
		else
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x200B, pos, false);
			CloseBracket(ref pos, ClosingRound, ref errors, false, end);
			return _SuccessStack[_Stackpos] = false;
		}
		if (innerRestrictions.Length > MaxTupleItems)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2041, pos, false, MaxTupleItems);
			return TypeSingularTuple(NStarType);
		}
		if (innerRestrictions.AllEqual() && !RecursiveType.Equals(innerRestrictions[0].Extra))
		{
			var inlineArrayNumber = innerRestrictions[0].Equals(BoolType) ? ~innerRestrictions.Length : innerRestrictions.Length;
			innerRestrictions[1].Replace(new(innerRestrictions.Length.ToString(),
				innerRestrictions[1].Pos, innerRestrictions[1].Container));
			innerRestrictions.RemoveEnd(2);
			if (!C.InlineArrays.TryGetValue(inlineArrayNumber, out _))
				C.InlineArrays.Add(inlineArrayNumber, (new(RandomVarName()), false));
		}
		NStarType = new(TupleBlockStack, innerRestrictions);
		return TypeSingularTuple(NStarType);
	}

	private bool TypeChain()
	{
		BranchCollection types = [];
		if (typeChainTemplate[^1].Length == 0)
			return _SuccessStack[_Stackpos] = false;
		return IncreaseStack(nameof(TypeChainIteration), currentTask: nameof(TypeChain2), pos_: pos,
			applyPos: true, applyCurrentTask: true, applyCurrentErl: true, currentExtra: types);
	}

	private bool TypeChain2()
	{
		if (!success || _TaskStack[_Stackpos] == nameof(IdentifierType2)
			&& _ExtraStack[_Stackpos - 1] is not (Stack<Block>, BranchCollection)
			|| extra is not BranchCollection typesBuffer)
		{
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		TransformErrorMessage();
		if (_ExtraStack[_Stackpos - 1] is (Stack<Block>, BranchCollection types))
			types.AddRange(typesBuffer);
		else
			_ExtraStack[_Stackpos - 1] = typesBuffer;
		return Default();
	}

	private bool TypeChainIteration()
	{
		if (_ExtraStack[_Stackpos - 1] is not BranchCollection types)
		{
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		if (typeChainTemplate[^1][0].RestrictionType.MainType.Equals(RecursiveBlockStack))
		{
			tpos.Add(0);
			typeDepth++;
			collectionTypes.Add(collectionTypes[^1]);
			return IncreaseStack(nameof(Type), currentTask: nameof(TypeChainIteration2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
		else if (typeChainTemplate[^1][0].RestrictionType.Equals(ObjectType))
		{
			tpos.Add(0);
			typeDepth++;
			collectionTypes.Add(collectionTypes[^1]);
			return IncreaseStack("List", currentTask: nameof(TypeChainIteration2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true,
				currentBranch: new("List", pos, pos + 1, container));
		}
		else if (TypeEqualsToPrimitive(typeChainTemplate[^1][tpos[^1]].RestrictionType, IntTypeName))
		{
			var minus = false;
			if (pos >= end)
			{
				GenerateUnexpectedEndOfTypeError(ref errors);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (IsCurrentLexemOperator("-"))
			{
				minus = true;
				_PosStack[_Stackpos] = ++pos;
			}
			if (pos >= end)
			{
				GenerateUnexpectedEndOfTypeError(ref errors);
				return _SuccessStack[_Stackpos] = false;
			}
			else if (lexems[pos].Type == LexemType.Int)
				_PosStack[_Stackpos] = ++pos;
			else
			{
				GenerateMessage(0x2016, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
			types.Add(new((minus ? ['-'] : new String()).AddRange(lexems[pos - 1].String), pos - 1, container));
		}
		_TaskStack[_Stackpos] = String.ReturnOrConstruct(nameof(TypeChainIteration2));
		return true;
	}

	private bool TypeChainIteration2()
	{
		if (_ExtraStack[_Stackpos - 1] is not BranchCollection types)
		{
			ReduceStack();
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		if (typeChainTemplate[^1][0].RestrictionType.Equals(ObjectType))
		{
			TransformErrorMessage();
			ReduceStack();
			if (treeBranch is null)
				return _SuccessStack[_Stackpos] = false;
			if (treeBranch.Name != "List")
				treeBranch.Extra = RecursiveType;
			else if (!treeBranch.Elements.Convert(x =>
			{
				if (x.Name != nameof(Hypername) || x.Length != 1)
					return false;
				if (PrimitiveTypes.ContainsKey(x[0].Name))
				{
					var NStarType = new NStarType(new(new Block(BlockType.Primitive, x[0].Name, 1)), NoBranches);
					x[0].Replace(new("type", x[0].Pos, x[0].Container) { Extra = NStarType });
					return true;
				}
				else if (CheckContainer(container, stack => C.TempTypes.TryGetValue(stack, out var containerTempTypes)
					&& containerTempTypes.Any(y => y.Name == x[0].Name), out _))
				{
					var NStarType = new NStarType(new(new Block(BlockType.Extra, x[0].Name, 1)), NoBranches);
					x[0].Replace(new("type", x[0].Pos, x[0].Container) { Extra = NStarType });
					return true;
				}
				return false;
			}).Any(x => x))
				treeBranch.Extra = GetListType(RecursiveType);
			types.Add(treeBranch);
			return Default();
		}
		if (extra is not NStarType InnerNStarType)
		{
			ReduceStack();
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		if (!success)
		{
			ReduceStack();
			types.Add(new("type", pos, container) { Extra = InnerNStarType });
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		String itemName = [];
		if (pos >= end)
		{
			ReduceStack();
			types = NoBranches;
			_ExtraStack[_Stackpos - 1] = types;
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (lexems[pos].Type == LexemType.Identifier)
		{
			itemName = lexems[pos].String;
			_PosStack[_Stackpos] = ++pos;
		}
		TreeBranch branch = new("type", pos - 1, container) { Extra = InnerNStarType };
		if (collectionTypes[^1] == TupleName && TypeEqualsToPrimitive(InnerNStarType, TupleName, false)
			&& InnerNStarType.ExtraTypes.Length == 2 && InnerNStarType.ExtraTypes[1].Name != "type"
			&& int.TryParse(InnerNStarType.ExtraTypes[1].Name.AsSpan(), out _))
			types.Add(branch);
		else if (itemName != [])
		{
			if (!types.TryAdd(itemName, branch))
				types.Add(branch);
		}
		else
			types.Add(branch);
		if (pos >= end)
		{
			ReduceStack();
			_ExtraStack[_Stackpos - 1] = NoBranches;
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemOperator(","))
		{
			if (!typeChainTemplate[^1][tpos[^1]].Package)
			{
				tpos[^1]++;
				if (tpos[^1] >= typeChainTemplate[^1].Length)
				{
					ReduceStack();
					return Default();
				}
			}
			return IncreaseStack(nameof(Type), pos_: pos + 1, applyPos: true, applyCurrentErl: true);
		}
		else
		{
			if (tpos[^1] >= typeChainTemplate[^1].Length - 1 || tpos[^1] >= typeChainTemplate[^1].Length - 2
				&& typeChainTemplate[^1][tpos[^1] + 1].Package)
			{
				ReduceStack();
				_ExtraStack[_Stackpos - 1] = types;
				return Default();
			}
			else
			{
				ReduceStack();
				_ExtraStack[_Stackpos - 1] = NoBranches;
				GenerateMessage(0x2018, pos, false);
				return _SuccessStack[_Stackpos] = false;
			}
		}
		void ReduceStack()
		{
			typeDepth--;
			tpos.RemoveAt(^1);
			collectionTypes.RemoveAt(^1);
		}
	}

	private bool TypeSingularTuple(NStarType NStarType)
	{
		if (pos < end && IsCurrentLexemOther(OpeningSquare))
		{
			_PosStack[_Stackpos] = ++pos;
			return TypeInt(NStarType);
		}
		else
		{
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			return Default();
		}
	}

	private bool TypeInt(NStarType NStarType)
	{
		if (pos >= end)
		{
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (lexems[pos].Type == LexemType.Int && int.TryParse(lexems[pos].String.AsSpan(), out var number))
		{
			if (number == 0)
				GenerateMessage(0x8004, pos, false);
			else if (number >= 2)
			{
				if (!C.TryGetSingularTupleSizeLimit(NStarType, out var limit))
				{
					_ExtraStack[_Stackpos - 1] = NullType;
					_TBStack[_Stackpos] = new("type", pos, container) { Extra = NullType };
					GenerateMessage(0x2043, pos, false, NStarType);
					CloseBracket(ref pos, ClosingSquare, ref errors, false, end);
					return Default();
				}
				else if (number > limit)
				{
					_ExtraStack[_Stackpos - 1] = NullType;
					_TBStack[_Stackpos] = new("type", pos, container) { Extra = NullType };
					GenerateMessage(0x2042, pos, false, NStarType, limit);
					CloseBracket(ref pos, ClosingSquare, ref errors, false, end);
					return Default();
				}
				var inlineArrayNumber = NStarType.Equals(BoolType) ? ~number : number;
				NStarType = new(TupleBlockStack,
					new([new TreeBranch("type", pos, container) { Extra = NStarType },
					new(number.ToString(), pos, container)]));
				if (!C.InlineArrays.TryGetValue(inlineArrayNumber, out _))
					C.InlineArrays.Add(inlineArrayNumber, (new(RandomVarName()), false));
			}
			_PosStack[_Stackpos] = ++pos;
			return TypeClosing(NStarType);
		}
		else if (lexems[pos].Type is LexemType.UnsignedInt or LexemType.LongInt or LexemType.UnsignedLongInt
			or LexemType.LongLong or LexemType.UnsignedLongLong or LexemType.Real or LexemType.Complex or LexemType.String)
		{
			_ExtraStack[_Stackpos - 1] = NullType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NullType };
			GenerateMessage(0x2017, pos, false);
			CloseBracket(ref pos, ClosingSquare, ref errors, false, end);
			return Default();
		}
		else
		{
			_ExtraStack[_Stackpos - 1] = NStarType;
			return IncreaseStack("Expr", currentTask: nameof(TypeInt2), pos_: pos,
				applyPos: true, applyCurrentTask: true, applyCurrentErl: true);
		}
	}

	private bool TypeInt2()
	{
		if (!success || treeBranch is null || _ExtraStack[_Stackpos - 1] is not NStarType OuterNStarType)
			return _SuccessStack[_Stackpos] = false;
		var targetBranch = treeBranch.Name == "Expr" && treeBranch.Length == 1 ? treeBranch[0] : treeBranch;
		if (!(treeBranch.Extra is null || targetBranch.Extra is NStarType NStarType
			&& TypesAreCompatible(C, NStarType, IntType, out var warning, [], out _, out _) && !warning))
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x2017, pos, false);
			return Default();
		}
		foreach (var x in targetBranch.Name == "List" ? targetBranch.Elements : [targetBranch])
		{
			if (!(x.Name == nameof(Hypername) && (x.Length == 1 || x.Length == 2 && x[1].Name == Indexes)))
				continue;
			if (CheckContainer(container, stack => C.UserDefinedConstants.TryGetValue(stack, out var containerConstants)
				&& containerConstants.ContainsKey(x[0].Name), out _))
				continue;
			NStarType TargetNStarType;
			UserDefinedType userDefinedType = default;
			if (PrimitiveTypes.ContainsKey(x[0].Name))
				TargetNStarType = new NStarType(new(new Block(BlockType.Primitive, x[0].Name, 1)), NoBranches);
			else if (CheckContainer(container, stack => C.TempTypes.TryGetValue(stack, out var containerTempTypes)
				&& containerTempTypes.Any(y => y.Name == x[0].Name), out _))
				TargetNStarType = new NStarType(new(new Block(BlockType.Extra, x[0].Name, 1)), NoBranches);
			else if (CheckContainer(container, stack => C.TypeExists((stack, x[0].Name), out _), out _)
				|| CheckContainer(container, stack => C.UserDefinedTypes.TryGetValue((stack, x[0].Name), out userDefinedType),
				out _))
				TargetNStarType = new NStarType(new(new Block((userDefinedType.Attributes & TypeAttributes.Delegate) switch
				{
					TypeAttributes.Delegate => BlockType.Delegate,
					TypeAttributes.Interface => BlockType.Interface,
					TypeAttributes.Enum => BlockType.Enum,
					TypeAttributes.Struct => BlockType.Struct,
					_ => BlockType.Class,
				}, x[0].Name, 1)), NoBranches);
			else
				continue;
			x[0].Replace(new("type", x[0].Pos, x[0].Container)
			{
				Extra = TargetNStarType
			});
			if (targetBranch.Name != "List")
				targetBranch.Replace(new("List", new(targetBranch.Name, targetBranch.Elements)));
		}
		if (OuterNStarType.MainType.TryPeek(out var block) && block.BlockType == BlockType.Class
			&& CheckContainer(container, stack => C.UserDefinedConstants.TryGetValue(stack, out var containerConstants)
			&& containerConstants.ContainsKey(block.Name), out var matchingContainer)
			&& C.UserDefinedConstants[matchingContainer][block.Name] is var constant
			&& constant.NStarType.MainType.Equals(DictionaryBlockStack)
			&& constant.NStarType.ExtraTypes.Length == 2 && constant.NStarType.ExtraTypes[0].Name == "type"
			&& constant.NStarType.ExtraTypes[0].Extra is NStarType KeyNStarType
			&& (KeyNStarType.MainType.Equals(RecursiveBlockStack) || KeyNStarType.MainType.Equals(TupleBlockStack)
			&& KeyNStarType.ExtraTypes.All(x => x.Name == "type" && x.Extra is NStarType NStarType
			&& NStarType.MainType.Equals(RecursiveBlockStack))) && constant.NStarType.ExtraTypes[1].Name == "type"
			&& constant.NStarType.ExtraTypes[1].Extra is NStarType ValueNStarType
			&& ValueNStarType.MainType.TryPeek(out block) && block.BlockType == BlockType.Other && block.Name == nameof(Class))
			return TypeClosing(new(OuterNStarType.MainType, new([.. OuterNStarType.ExtraTypes, targetBranch])));
		return TypeClosing(new(TupleBlockStack, new([new("type", OuterNStarType.ExtraTypes.Length != 0
			? OuterNStarType.ExtraTypes[0].Pos : treeBranch.Pos - 2, container) { Extra = OuterNStarType }, targetBranch])));
	}

	private bool TypeClass()
	{
		if (!success || extra is not NStarType NStarType)
			return _SuccessStack[_Stackpos] = false;
		else
		{
			var t = C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container, registeredTypes[registeredTypesPos].Name)];
			t.BaseTypes = NStarType;
			C.UserDefinedTypes[(registeredTypes[registeredTypesPos].Container, registeredTypes[registeredTypesPos].Name)] = t;
			_TBStack[_Stackpos]?.Add(treeBranch ?? TreeBranch.DoNotAdd());
			pos = registeredTypes[registeredTypesPos++].End;
			return TypeSingularTuple(new(new(new Block(BlockType.Other, nameof(Class), 1)),
				new([new TreeBranch(nameof(Class), start, pos, container) { Extra = t }])));
		}
	}

	private bool TypeClosing(NStarType NStarType)
	{
		if (pos >= end)
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			GenerateUnexpectedEndOfTypeError(ref errors);
			return _SuccessStack[_Stackpos] = false;
		}
		else if (IsCurrentLexemOperator(","))
		{
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			return Default();
		}
		else if (IsLexemOther(pos, [")", "]"]))
		{
			if (!(_Stackpos >= 3 && _TaskStack[_Stackpos] == nameof(IdentifierType2)
				&& _ExtraStack[_Stackpos - 1] is NStarType RecursiveNStarType && RecursiveNStarType.Equals(RecursiveType)))
				_PosStack[_Stackpos] = ++pos;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos - 1, container) { Extra = NStarType };
			return Default();
		}
		else
		{
			NStarType = NullType;
			_ExtraStack[_Stackpos - 1] = NStarType;
			_TBStack[_Stackpos] = new("type", pos, container) { Extra = NStarType };
			GenerateMessage(0x200D, pos, false);
			CloseBracket(ref pos, "]", ref errors, false, end);
			return _SuccessStack[_Stackpos] = false;
		}
	}

	private bool BasicExpr()
	{
		var s = lexems[pos].String;
		if (lexems[pos].Type == LexemType.Keyword && BasicExprKeywords.Contains(s.ToString())
			|| lexems[pos].Type == LexemType.Identifier && BasicExprOperators.Contains(s.ToString()))
		{
			pos++;
			_TBStack[_Stackpos] = new(s, pos - 1, pos, container)
			{
				Extra = s.AsSpan() switch
				{
					NullString => NullType,
					"true" or False => BoolType,
					"this" => new(new(container), NoBranches),
					_ => RealType,
				}
			};
			return Default();
		}
		else if (lexems[pos].Type == LexemType.Int)
		{
			pos++;
			NStarType NStarType;
			if (s[^1] != 'n')
				s = s.Add('n');
			if (byte.TryParse(CreateVar(s[..^1].ToString(), out var systemString), out _))
				NStarType = ByteType;
			else if (short.TryParse(systemString, out _))
				NStarType = ShortIntType;
			else if (ushort.TryParse(systemString, out _))
				NStarType = UnsignedShortIntType;
			else
				NStarType = IntType;
			_TBStack[_Stackpos] = new(s, pos - 1, pos, container)
			{
				Extra = NStarType
			};
			return Default();
		}
		else if (lexems[pos].Type == LexemType.UnsignedInt)
		{
			pos++;
			_TBStack[_Stackpos] = new(s[^1] == 'u' ? s : s.Add('u'), pos - 1, pos, container) { Extra = UnsignedIntType };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.LongInt)
		{
			pos++;
			_TBStack[_Stackpos] = new(s[^1] == 'L' ? s : s.Add('L'), pos - 1, pos, container) { Extra = LongIntType };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.UnsignedLongInt)
		{
			pos++;
			_TBStack[_Stackpos] = new(s.EndsWith("uL") ? s : s.AddRange("uL"), pos - 1, pos, container)
			{
				Extra = UnsignedLongIntType
			};
			return Default();
		}
		else if (lexems[pos].Type == LexemType.LongLong)
		{
			pos++;
			_TBStack[_Stackpos] = new(s.EndsWith("LL") ? s : s.AddRange("LL"), pos - 1, pos, container)
			{
				Extra = LongLongType
			};
			return Default();
		}
		else if (lexems[pos].Type == LexemType.UnsignedLongLong)
		{
			pos++;
			_TBStack[_Stackpos] = new(s.EndsWith("uLL") ? s : s.AddRange("uLL"), pos - 1, pos, container)
			{
				Extra = UnsignedLongLongType
			};
			return Default();
		}
		else if (lexems[pos].Type == LexemType.Real)
		{
			pos++;
			_TBStack[_Stackpos] = new(s[^1] == 'r' ? s : s.Add('r'), pos - 1, pos, container) { Extra = RealType };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.Decimal)
		{
			pos++;
			_TBStack[_Stackpos] = new(s[^1] == 'm' ? s : s.Add('m'), pos - 1, pos, container) { Extra = DecimalType };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.Complex)
		{
			pos++;
			_TBStack[_Stackpos] = new(s[^1] is 'c' or 'i' ? s : s.Add('c'), pos - 1, pos, container) { Extra = ComplexType };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.OtherNumber && TryParse(s.AsSpan(), out var value))
		{
			pos++;
			_TBStack[_Stackpos] = new(s, pos - 1, pos, container) { Extra = value.GetNStarType() };
			return Default();
		}
		else if (lexems[pos].Type == LexemType.String)
		{
			pos++;
			_TBStack[_Stackpos] = new(s, pos - 1, pos, container) { Extra = StringType };
			return Default();
		}
		else if (IsCurrentLexemOther(OpeningRound))
		{
			pos++;
			if (IsCurrentLexemOther(ClosingRound))
			{
				_TBStack[_Stackpos] = new("List", pos - 1, container);
				pos++;
				return Default();
			}
			return IncreaseStack("Expr", currentTask: nameof(BasicExpr2), pos_: pos, applyPos: true,
				applyCurrentTask: true, currentBranch: new("Expr", pos, container), assignCurrentBranch: true);
		}
		else if (IsCurrentLexemOther(OpeningFigure)
			&& C.UnnamedTypeStartIndexes.TryGetValue(container, out var containerStartIndexes)
			&& containerStartIndexes.Find(x => int.TryParse(x[1..].AsSpan(), out var otherUnnamedIndex)
			&& otherUnnamedIndex == ((container.Length == 0) ? globalUnnamedIndex : container.Peek().UnnamedIndex))
			is var startIndex && startIndex is not null
			&& C.UserDefinedTypes.ContainsKey((container, startIndex)))
		{
			pos++;
			if (IsCurrentLexemOther(ClosingFigure))
			{
				_TBStack[_Stackpos] = new(nameof(ClassMain), pos - 1, container);
				pos++;
				return Default();
			}
			_ = (container.Length == 0) ? globalUnnamedIndex++ : container.Peek().UnnamedIndex++;
			return IncreaseStack(nameof(ClassMain), currentTask: nameof(BasicExpr3),
				applyCurrentTask: true, currentBranch: new("Expr", pos, container), assignCurrentBranch: true,
				container_: new(container.Append(new(BlockType.Class, startIndex, 1))));
		}
		else if (IsCurrentLexemOperator("typeof"))
		{
			pos++;
			if (!IsCurrentLexemOther(OpeningRound))
			{
				GenerateMessage(0x200A, pos, true);
				return EndWithEmpty();
			}
			pos++;
			if (IsCurrentLexemOther(ClosingRound))
			{
				GenerateMessage(0x200E, pos, true);
				pos++;
				return EndWithEmpty();
			}
			return IncreaseStack("Expr", currentTask: nameof(BasicExpr2), pos_: pos, applyPos: true,
				applyCurrentTask: true, currentBranch: new("typeof", pos, container), assignCurrentBranch: true);
		}
		else
			return _SuccessStack[_Stackpos] = false;
	}

	private bool BasicExpr2()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		else if (IsCurrentLexemOther(ClosingRound))
			pos++;
		else
			return EndWithError(0x200B, pos, true);
		if (_TBStack[_Stackpos] is not null && _TBStack[_Stackpos]!.Name == "typeof")
			return EndWithAdding(true);
		else
			return EndWithAssigning(true);
	}

	private bool BasicExpr3()
	{
		if (!success)
			return _SuccessStack[_Stackpos] = false;
		else if (pos < end && IsCurrentLexemOther(ClosingFigure))
			pos++;
		else
			return EndWithError(0x200B, pos, true);
		return EndWithAssigning(true);
	}

	private bool Default()
	{
		_SuccessStack[_Stackpos] = true;
		return false;
	}

	private void SkipSemicolonsAndNewLines()
	{
		while (pos < end && lexems[pos].Type == LexemType.Other && (lexems[pos].String == ";" || lexems[pos].String == "\r\n"))
		{
			pos++;
			if (lexems[pos - 1].String != ";" || _TBStack[_Stackpos] is null || !(_TBStack[_Stackpos]?.Length >= 1))
				continue;
			if (new List<String>
			{
				"if", "if!", "else", ElseIf, ElseIfNot, WhileString, WhileNot, Repeat, "for", "loop", LoopWhile,
				"loop-while!"
			}.Contains(item: _TBStack[_Stackpos]?[^1].Name ?? "") && treeBranch is null)
				AppendBranch(nameof(Main), new(nameof(Main), pos - 1, pos, container));
		}
	}

	private void TransformErrorMessage()
	{
		_ErLStack[_Stackpos].AddRange(errors ?? []);
		_ErLStack[_Stackpos + 1] = [];
	}

	private void TransformErrorMessage2()
	{
		TransformErrorMessage();
		_TBStack[_Stackpos + 1] = null;
	}

	private void TransformErrorMessageAndAppendBranch(String string_)
	{
		TransformErrorMessage();
		AppendBranch(string_);
	}

	private bool EndWithError(ushort code, Index pos, bool result, params dynamic[] parameters)
	{
		GenerateMessage(code, pos, true, parameters);
		_SuccessStack[_Stackpos] = result;
		return false;
	}

	private bool EndWithAdding(bool addError)
	{
		if (addError)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (treeBranch is not null)
			_TBStack[_Stackpos]?.Add(treeBranch);
		return Default();
	}

	private bool EndWithAssigning(bool addError)
	{
		if (addError)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos] = treeBranch;
		return Default();
	}

	private bool EndWithAddingOrAssigning(bool addError, int posToInsert)
	{
		if (addError)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		if (_TBStack[_Stackpos] is null || _TBStack[_Stackpos]?.Length == 0
			&& !(task == nameof(Expr2) && _TaskStack[_Stackpos - 1].AsSpan() is not (nameof(BasicExpr2) or nameof(TypeInt2))
			&& treeBranch is not null && treeBranch.Name.AsSpan() is not ("Expr" or Assignment or DeclarationAssignment)))
			_TBStack[_Stackpos] = treeBranch;
		else
			_TBStack[_Stackpos]?.Insert(posToInsert, treeBranch ?? TreeBranch.DoNotAdd());
		return Default();
	}

	private bool EndWithEmpty(bool addError = false)
	{
		if (addError)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		_TBStack[_Stackpos] = null;
		return Default();
	}

	private void AppendBranch(string newInfo) => AppendBranch(String.ReturnOrConstruct(newInfo));

	private void AppendBranch(String newInfo) => AppendBranch(newInfo, treeBranch ?? TreeBranch.DoNotAdd());

	private void AppendBranch(string newInfo, TreeBranch newBranch) =>
		AppendBranch(String.ReturnOrConstruct(newInfo), newBranch);

	private void AppendBranch(String newInfo, TreeBranch newBranch)
	{
		if (_TBStack[_Stackpos] is null)
			_TBStack[_Stackpos] = new(newInfo, newBranch, container);
		else
		{
			_TBStack[_Stackpos]?.Name = newInfo;
			_TBStack[_Stackpos]?.Add(newBranch);
		}
	}

	public static bool TryParse(ReadOnlySpan<char> s, [MaybeNullWhen(false)] out object result)
	{
		result = default;
		ReadOnlySpan<char> s2;
		if (s.Length == 0)
			return false;
		else if (s is NullString)
			result = null!;
		else if (s is "true" or False)
			result = s is "true";
		else if (s is "Infty")
			result = double.PositiveInfinity;
		else if (s is "-Infty")
			result = double.NegativeInfinity;
		else if (s is "Uncty")
			result = double.NaN;
		else if (s is "Pi")
			result = PI;
		else if (s is "E")
			result = E;
		else if (s[0] is not (>= '0' and <= '9' or '+' or '-') && s[^1] is not ('\"' or '\'' or '\\'))
			return false;
		else if (s[^1] == 'n')
		{
			if (byte.TryParse(s[..^1], out var y))
				result = y;
			else if (short.TryParse(s[..^1], out var si))
				result = si;
			else if (ushort.TryParse(s[..^1], out var usi))
				result = usi;
			else if (int.TryParse(s[..^1], out var i))
				result = i;
			else
				return false;
		}
		else if (s[^1] == 'u')
		{
			if (uint.TryParse(s[..^1], out var ui))
				result = ui;
			else
				return false;
		}
		else if (s[^1] == 'L')
		{
			s2 = s[..^1];
			var @double = false;
			if (s2.EndsWith('L'))
			{
				@double = true;
				s2 = s2[..^1];
			}
			if (s2.EndsWith('u'))
			{
				s2 = s2[..^1];
				if (!@double && ulong.TryParse(s2, out var ul))
					result = ul;
				else if (MpuT.TryParse(s2, out var ull))
					result = ull;
				else
					return false;
				return true;
			}
			else
			{
				if (!@double && long.TryParse(s2, out var l))
					result = l;
				else if (MpzT.TryParse(s2, out var ll))
					result = ll;
				else
					return false;
				return true;
			}
		}
		else if (s[^1] == 'r')
		{
			s2 = s[..^1];
			var modifier = 0;
			if (s2.EndsWith('L'))
			{
				modifier++;
				s2 = s2[..^1];
				if (s2.EndsWith('u'))
				{
					modifier++;
					s2 = s2[..^1];
				}
			}
			if (!s2.All(x => (uint)(x - '0') <= 9 || CharsAllowedInNumber.Contains(x)))
				return false;
			if (modifier == 0 && double.TryParse(s2, out var r))
				result = r;
			else if (modifier == 2 && UnsignedLongReal.TryParse(s2, null, out var ulr))
				result = ulr;
			else if (modifier == 1 && LongReal.TryParse(s2, null, out var lr))
				result = lr;
			else
				return false;
		}
		else if (s[^1] == 'm')
		{
			s2 = s[..^1];
			var modifier = 0;
			if (s2.EndsWith('L'))
			{
				modifier++;
				s2 = s2[..^1];
				if (s2.EndsWith('u'))
				{
					modifier++;
					s2 = s2[..^1];
				}
			}
			if (!s2.All(x => (uint)(x - '0') <= 9 || CharsAllowedInNumber.Contains(x)))
				return false;
			if (modifier == 0 && double.TryParse(s2, out var r))
			{
				if (!decimal.TryParse(s2, out var m))
					m = r.ToDecimal();
				result = m;
			}
			else if (modifier == 2 && UnsignedLongDecimal.TryParse(s2, null, out var ulm))
				result = ulm;
			else if (modifier == 1 && LongDecimal.TryParse(s2, null, out var lm))
				result = lm;
			else
				return false;
		}
		else if (s[^1] == 'c')
		{
			s2 = s[..^1];
			var modifier = 0;
			if (s2.EndsWith('m'))
			{
				modifier++;
				s2 = s2[..^1];
				if (s2.EndsWith('L'))
				{
					modifier++;
					s2 = s2[..^1];
				}
			}
			else if (s2.EndsWith('L'))
			{
				modifier = 3;
				s2 = s2[..^1];
			}
			if (!s2.All(x => (uint)(x - '0') <= 9 || CharsAllowedInNumber.Contains(x)))
				return false;
			if (modifier == 0 && double.TryParse(s2, out var r))
				result = new Complex(r, 0d);
			else if (modifier == 1 && double.TryParse(s2, out r))
			{
				if (!decimal.TryParse(s2, out var m))
					m = r.ToDecimal();
				result = new Deccomplex(m, 0m);
			}
			else if (modifier == 2 && LongDecimal.TryParse(s2, out var lm))
				result = new LongDeccomplex(lm, 0m);
			else if (modifier == 3 && LongReal.TryParse(s2, out var lc))
				result = new LongComplex(lc, 0d);
			else
				return false;
		}
		else if (s[^1] == 'i')
		{
			s2 = s[..^1];
			var modifier = 0;
			if (s2.EndsWith('m'))
			{
				modifier++;
				s2 = s2[..^1];
				if (s2.EndsWith('L'))
				{
					modifier++;
					s2 = s2[..^1];
				}
			}
			else if (s2.EndsWith('L'))
			{
				modifier = 3;
				s2 = s2[..^1];
			}
			if (!s2.All(x => (uint)(x - '0') <= 9 || CharsAllowedInNumber.Contains(x)))
				return false;
			if (modifier == 0 && double.TryParse(s2, out var r))
				result = new Complex(0d, r);
			else if (modifier == 1 && double.TryParse(s2, out r))
			{
				if (!decimal.TryParse(s2, out var m))
					m = r.ToDecimal();
				result = new Deccomplex(0m, m);
			}
			else if (modifier == 2 && LongDecimal.TryParse(s2, out var lm))
				result = new LongDeccomplex(0m, lm);
			else if (modifier == 3 && LongReal.TryParse(s2, out var lc))
				result = new LongComplex(0d, lc);
			else
				return false;
		}
		else if (s[0] == '\"' && s[^1] == '\"')
			result = ((String)s).RemoveQuotes();
		else if (s[0] == '\'' && s[^1] == '\'')
			result = s.Length <= 2 ? '\0' : ((String)s).RemoveQuotes()[0];
		else if (s.Length >= 3 && s[0] == '@' && s[1] == '\"' && s[^1] == '\"')
			result = ((String)s)[2..^1].Replace("\"\"", "\"");
		else if (Quotes.IsRawString(s, out var output))
			result = output;
		else if (byte.TryParse(s, out var y))
			result = y;
		else if (short.TryParse(s, out var si))
			result = si;
		else if (ushort.TryParse(s, out var usi))
			result = usi;
		else if (int.TryParse(s, out var i))
			result = i;
		else if (uint.TryParse(s, out var ui))
			result = ui;
		else if (long.TryParse(s, out var l))
			result = l;
		else if (ulong.TryParse(s, out var ul))
			result = ul;
		else if (double.TryParse(s, out var d))
			result = d;
		else
			return false;
		return true;
	}

	private void CloseBracket(ref int pos, String bracket, ref List<String>? errors, bool produceWreck, int end = -1)
	{
		while (pos < (end == -1 ? lexems.Length : end))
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
				if (s == OpeningRound)
					CloseBracket(ref pos, ClosingRound, ref errors, produceWreck);
				else if (s == OpeningSquare)
					CloseBracket(ref pos, ClosingSquare, ref errors, produceWreck);
				else
					CloseBracket(ref pos, ClosingFigure, ref errors, produceWreck);
			}
			else if (s.Length == 1 && s[0] is ')' or ']' or '}' || bracket != ClosingFigure && s.AsSpan() is ";" or "\r\n")
			{
				if (produceWreck)
					GenerateMessage(0x9011, pos, false, bracket);
				return;
			}
			else
				pos++;
		}
		return;
	}

	private void ValidateLocalName(NStarType NStarType)
	{
		var bTypeContext = NStarType.MainType.Equals(RecursiveBlockStack);
		if (bTypeContext)
			ValidateTypeName();
		else
			ValidateLocalNonTypeName(NStarType);
	}

	private void ValidateTypeName()
	{
		if (CodeStyleRules.TestEnvironment)
			return;
		if (lexems[pos].String.Length == 1 && lexems[pos].String[0] != 'T')
			GenerateMessage(0x8016, pos, false);
		if (lexems[pos].String[0] != 'T' || lexems[pos].String.Length != 1
			&& (lexems[pos].String.ToHashSet().ExceptWith("0123456789_").Length == 1
			? lexems[pos].String.GetSlice(1).ToHashSet().ExceptWith("0123456789").Length != 0
			: !char.IsUpper(lexems[pos].String[1])))
			GenerateMessage(0x8019, pos, false);
	}

	private void ValidateLocalNonTypeName(NStarType NStarType)
	{
		if (CodeStyleRules.TestEnvironment)
			return;
		if (NStarType.MainType.TryPeek(out var block) && block.BlockType == BlockType.Primitive && block.Name == "var")
			return;
		var bNumberContext = NStarType.MainType.Length == 1
			&& NStarType.MainType.TryPeek(out block) && block.Name.AsSpan() is ByteTypeName or ShortIntTypeName or UnsignedShortIntTypeName
			or IntTypeName or UnsignedIntTypeName or LongIntTypeName or UnsignedLongIntTypeName or LongLongTypeName or UnsignedLongLongTypeName
			or RealTypeName or DecimalTypeName or LongRealTypeName or ComplexTypeName or LongComplexTypeName
			&& NStarType.ExtraTypes.Length == 0;
		var bStringContext = TypeEqualsToPrimitive(NStarType, StringTypeName);
		string allowedLetters;
		int warningCode;
		if (bNumberContext)
		{
			allowedLetters = "ijknxyz";
			warningCode = 0x8014;
		}
		else if (bStringContext)
		{
			allowedLetters = "sxyz";
			warningCode = 0x8015;
		}
		else
		{
			allowedLetters = "xyz";
			warningCode = 0x8017;
		}
		if (lexems[pos].String.Length == 1
			&& !allowedLetters.Contains(lexems[pos].String[0]))
			GenerateMessage((ushort)warningCode, pos, false);
		else if (lexems[pos].String.Length != 1
			&& lexems[pos].String.ToHashSet().ExceptWith("0123456789_").Length == 1)
			GenerateMessage(0x801A, pos, false);
	}

	private void GenerateMessage(ushort code, Index pos, bool savePrevious, params dynamic[] parameters)
	{
		if (savePrevious)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		C.GenerateMessage(_ErLStack[_Stackpos], code, lexems[pos].LineN, lexems[pos].Pos, parameters);
		if (code >> 12 == 0x9)
			errorOccurred = 2;
	}

	private void GenerateUnexpectedEndError(bool savePrevious = false)
	{
		if (savePrevious)
			_ErLStack[_Stackpos].AddRange(errors ?? []);
		C.GenerateMessage(_ErLStack[_Stackpos], 0x2000, lexems[pos - 1].LineN,
			lexems[pos - 1].Pos + lexems[pos - 1].String.Length);
	}

	private void GenerateUnexpectedEndOfTypeError(ref List<String>? errors) =>
		errors?.Add("Error in line " + lexems[pos - 1].LineN.ToString() + " at position "
			+ (lexems[pos - 1].Pos + lexems[pos - 1].String.Length).ToString() + ": unexpected end of type reached");

	[GeneratedRegex("^[A-Za-zА-Яа-я_][0-9A-Za-zА-Яа-я_]*$")]
	private static partial Regex WordRegex();
}
