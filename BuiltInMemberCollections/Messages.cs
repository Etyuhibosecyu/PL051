namespace PL051.NStar;

public static class Messages
{
	public static void GenerateMessage(this BuiltInMemberCollections C, ref List<String>? errors,
		ushort code, int line, int column, params dynamic[] parameters) =>
		GenerateMessage(C, errors ??= [], code, line, column, parameters);

	public static void GenerateMessage(this BuiltInMemberCollections C, List<String> errors,
		ushort code, int line, int column, params dynamic[] parameters)
	{
		var codeString = Convert.ToString(code, 16).ToUpper().PadLeft(4, '0');
		if (C.SuppressedWarnings.Any(x => x.Code == code && line >= x.StartLine && line <= x.EndLine))
			return;
		errors.Add(new(codeString[0] switch
		{
			'1' => "Preprocessor error ",
			'8' => "Warning ",
			'9' => "Wreck ",
			'F' => "Technical wreck ",
			>= '0' and <= '7' => "Error ",
			_ => throw new InvalidOperationException(),
		} + codeString + " in line " + line.ToString() + " at position " + column.ToString() + ": " + code switch
		{
			0x0000 => "unexpected end of code reached",
			0x0001 => "too large number; long long type cannot be used in this context",
			0x0002 => "unrecognized escape-sequence",
			0x0003 => "unrecognized sequence of symbols",
			0x0004 => "expected: identifier",
			0x0005 => "incorrect word or order of words in construction declaration",
			0x0006 => $"the type \"{parameters[0]}\" is the standard root PL051 type and cannot be redefined",
			0x0007 => $"the type \"{parameters[0]}\" is already defined in this region",
			0x0008 => $"the type \"{parameters[0]}\" is nearest to this outer type",
			0x0009 => "a static class cannot be derived",
			0x000A => "the static functions are allowed only inside the classes",
			0x000B => $"the function \"{parameters[0]}\" is the standard root PL051 function and cannot be redefined",
			0x000C => "the private and protected types are allowed only inside the other types",
			0x000D => "the function cannot have same name as its container class",
			0x000E => "end of the line must follow the abstract or extern function declaration,"
				+ " \"{\" or \"=>\" - the other ones",
			0x000F => "the constructors are allowed only inside the classes",
			0x0010 => parameters[0] + "\" is reserved for next versions of PL051 and cannot be used",
			0x0011 => "expected: {",
			0x0012 => "the megaclass cannot be abstract or sealed",
			0x0013 => "the record cannot be derived",
			0x0014 => "the record must have the parameter list, at least empty one",
			0x0015 => "end of the line must follow the record declaration",
			0x0016 => "the struct or interface declaration cannot contain the keywords \"abstract\", \"sealed\" or \"static\"",
			0x0017 => "the struct members cannot be abstract",
			0x0018 => "to large or too small literal for this type suffix;"
				+ $" there is allowed from {parameters[0]} to {parameters[1]}",
			0x0019 => "the wrong literal for this type suffix; there are allowed only the integer numbers",
			0x001A => "the operators are allowed only inside the classes, structs or interfaces",
			0x001B => "the operators are not allowed only inside the static classes",
			0x001C => "expected the operator itself (for example, \"+\", \"<<\" or \"==\")",
			0x001D => "cannot overload the operator \"!=\" - in PL051 it is created automatically after the operator \"==\"",
			0x001E => "cannot overload this operator; the overloadable operators are: "
				+ String.Join(' ', BuiltInMemberCollections.OverloadableOperators),
			0x001F => "the extern functions cannot be protected and/or internal, they are private",
			0x0020 => "expected: library name (as the string, is entered in the quotes)",
			0x0021 => "the library name for the extern function cannot be empty",
			0x0FFF => parameters[0],
			0x1000 => "expected a preprocessor directive",
			0x1001 => "the preprocessor definitions are allowed only before the remaining code",
			0x1002 => "expected a preprocessor definition name",
			0x1003 => "the preprocessor definition name cannot contain the small letters",
			0x1004 => "invalid characters after the preprocessor directive",
			0x1005 => "the preprocessor condition can contain only the operators \"&&\", \"||\" and \"!\"",
			0x1006 => "the \"elseif\", \"else\" or \"endif\" preprocessor directives must have the matching \"if\"",
			0x1007 => "unexpected end after the preprocessor directive",
			0x1008 => "the unclosed \"if\" preprocessor directive detected",
			0x1009 => "unknown preprocessor directive \"#" + parameters[0] + "\"",
			0x100A => "expected: \"disable\" or \"restore\"",
			0x100B => "expected: warning code or \"multiline\"",
			0x100C => "wrong characters in the warning code",
			0x100D => "expected: warning code - the error or wreck codes are forbidden",
			0x100E => "wrong characters in the warning code - the capital letters are used",
			0x100F => "invalid \"#pragma warning restore\" without the \"#pragma warning disable multiline\""
				+ " with the same code",
			0x1010 => "invalid duplicate of the \"#pragma warning disable multiline\" with the same code",
			0x1011 => "invalid \"#pragma warning disable multiline\" without the \"#pragma warning restore\""
				+ " with the same code",
			0x1012 => "invalid warning code \"" + parameters[0] + "\"",
			0x1013 => "unknown error",
			0x2000 => "unexpected end of code reached",
			0x2001 => "expected: identifier",
			0x2002 => "expected: end of the line",
			0x2003 => "expected: {",
			0x2004 => "expected: }",
			0x2005 => "expected: methods or }",
			0x2006 => "expected: \":\"",
			0x2007 => "unrecognized construction",
			0x2008 => "expected: " + parameters[0],
			0x2009 => $"ambiguous operator combination \"{parameters[0]}\" and \"{parameters[1]}\"" +
				" detected - use parentheses for clarification",
			0x200A => "expected: (",
			0x200B => "expected: )",
			0x200C => "expected: [",
			0x200D => "expected: ]",
			0x200E => "expected: expression",
			0x200F => "expected: \"if\" or \"else\"",
			0x2010 => "expected: \"loop\" or \"while\" or \"repeat\" or \"for\"",
			0x2011 => "expected: \"continue\" or \"break\"",
			0x2012 => "expected: identifier or basic expression or expression in round brackets",
			0x2013 => "expected: \"in\"",
			0x2014 => "expected: \"null\" or identifier or tuple",
			0x2015 => "expected: non-sealed class or interface",
			0x2016 => "expected: int number; variables and complex expressions at this place are under development",
			0x2017 => "this expression must be implicitly convertible to the \"int\" type",
			0x2018 => "expected: comma; chain of indexes is not ended",
			0x2019 => "incorrect construction in parameters list",
			0x201A => "the parameter with the \"params\" keyword must be last in the list",
			0x201B => "the parameters without the default value and without the \"params\" modifier must appear" +
				" before the parameters with the default value" + (parameters[0] ? "; expected: identifier" : ""),
			0x201C => "at present time the \"is\" operator can be used only with \"null\" and the types",
			0x201D => "only the variables can be assigned",
			0x201E => $"the keyword \"{parameters[0]}\" is under development",
			0x201F => "the division by the integer zero is forbidden",
			0x2020 => "incorrect word or order of words in construction declaration",
			0x2021 => $"the property or constant \"{parameters[0]}\" is already defined in this region",
			0x2022 => "the keyword \"var\" is not a type and cannot be used inside the type",
			0x2023 => $"cannot create an instance of the abstract type \"{parameters[0]}\"",
			0x2024 => $"cannot create an instance of the static type \"{parameters[0]}\"",
			0x2025 => "incorrect construction after type name",
			0x2026 => $"the type \"{parameters[0]}\" is not defined in this location",
			0x2027 => "incorrect type with \"short\" or \"long\" word",
			0x2028 => "incorrect type with \"unsigned\" word",
			0x2029 => $"only the exception types can be caught - the type \"{parameters[0]}\" is not an exception type",
			0x202A => $"the identifier \"{parameters[0]}\" is still not implemented, wait for next versions",
			0x202B => $"the end of identifier \"{parameters[0]}\" is still not implemented, wait for next versions",
			0x202C => $"the namespace \"{parameters[0]}\" is outdated, consider using {parameters[1]} instead",
			0x202D => $"the type \"{parameters[0]}\" is outdated, consider using {parameters[1]} instead",
			0x202E => $"the end of identifier \"{parameters[0]}\" is outdated, consider using "
				+ parameters[1] + " instead",
			0x202F => "the properties can only have the proper access, no public",
			0x2030 => "the \"new\" keyword is forbidden here",
			0x2031 => "the \"new\" keyword with implicit type is under development",
			0x2032 => $"the function \"{parameters[0]}\" with these parameter types is already defined in this region",
			0x2033 => "the switch expression cannot be empty",
			0x2034 => "the switch expression cannot contain cases after \"_\"",
			0x2035 => "the property cannot be static and required at the same time",
			0x2036 => "the struct or the interface can be derived only from the interfaces",
			0x2037 => $"the type \"{parameters[0]}\" is polymorph and requires the parameters",
			0x2038 => "expected: non-sealed class except \"object\" or interface",
			0x2039 => "the prefix increment/decrement operators (\"++x\") were removed from PL051" +
				" because of their obscurity and ability to produce the \"dirty\" code;" +
				" use either the postfix increment/decrement operators (\"x++\")" +
				" or the composite assignment operators (\"x += 1\")",
			0x203A => $"the identifier \"{parameters[0]}\" is reserved for next versions of PL051 and cannot be used",
			0x203B => $"the end of identifier \"{parameters[0]}\" is reserved for next versions of PL051" +
				" and cannot be used",
			0x203C => "the constants cannot have getters or setters",
			0x203D => "the constant must have a value",
			0x203E => $"cannot use the enum \"{parameters[0]}\" before its declaration",
			0x203F => "the enum cannot be derived from the enum",
			0x2040 => "the enum must have at least one member",
			0x2041 => $"the non-singular tuple cannot have more than {parameters[0]} items;"
				+ " group them into several nested tuples or convert to one type and use singular tuple",
			0x2042 => $"the singular tuple of type {parameters[0]} cannot have more than {parameters[1]} items;"
				+ " use the list for more ones",
			0x2043 => $"the singular tuple of type {parameters[0]} is under development; use the list for that type",
			0x2044 => "the labeled loop cannot have the condition",
			0x2045 => "the property cannot have the explicit access methods and the automatic ones at the same time",
			0x2046 => "the constant cannot have the explicit access methods",
			0x2047 => "the property cannot have the explicit access methods and the initializer at the same time",
			0x2048 => "goto is a bad operator, it worsens the organization of the code;" +
				" PL051 refused from its using intentionally",
			0x2049 => "the abstract property cannot have the explicit access methods or the initializer",
			0x204A => "only the first base type of the class can be non-interface",
			0x204B => "the property name \"" + parameters[0]
				+ "\" is equal to an already defined in this region property of method",
			0x204C => "the type cannot be derived from itself",
			0x204D => "the type cannot be derived from itself through the other type",
			0x204E => "expected: the type derived from \"Attribute\" (transitive deriving is not read from bottom to top)",
			0x204F => "the constructors without the parameters cannot be implicit",
			0x4000 => $"internal compiler error #{parameters[0]}",
			0x4001 => $"the identifier \"{parameters[0]}\" is not defined in this location",
			0x4002 => "cannot apply this operator to this constant",
			0x4003 => "cannot compute factorial of this constant",
			0x4004 => "the division by the integer zero is forbidden",
			0x4005 => $"cannot apply the operator \"{parameters[0]}\" to the type \"{parameters[1]}\"",
			0x4006 => $"cannot apply the operator \"{parameters[0]}\" to the types \"" + parameters[1]
				+ "\" and \"" + parameters[2] + "\"",
			0x4007 => "the strings cannot be subtracted",
			0x4008 => "the string cannot be multiplied by the string",
			0x4009 => "the strings cannot be divided or give the remainder (%)",
			0x400A => "the abstract members can be located only inside the abstract classes",
			0x400B => "at present time the index in the tuple must be a compilation-time constant",
			0x400C => $"incorrect construction is passing with the \"{parameters[0]}\" keyword",
			0x400D => "cannot compute this expression",
			0x400E => $"the operator \"{parameters[0]}\" requires the third operand",
			0x400F => "cannot use the \"?\" operator in this context",
			0x4010 => $"the variable \"{parameters[0]}\" is not defined in this location;" +
				" multiconst functions cannot use variables that are outside of the function",
			0x4011 => "the variable declared with the keyword \"var\" must be assigned explicitly and in the same expression",
			0x4012 => "one cannot use the local variable \"" + parameters[0]
				+ "\" before it is declared or inside such declaration in line "
				+ parameters[1] + " at position " + parameters[2],
			0x4013 => $"the variable \"{parameters[0]}\" is already defined in this location" +
				$" or in the location that contains this in line {parameters[1]} at position " + parameters[2],
			0x4014 => parameters[0] ?? $"cannot convert from the type \"{parameters[1]}\" to the type \"{parameters[2]}\""
				+ $" during {parameters[3]}" + (TypeEqualsToPrimitive(parameters[2], StringTypeName)
				? " - use an addition of zero-length string for this" : ""),
			0x4015 => $"there is no implicit conversion from the type \"{parameters[0]}\" to \"" + parameters[1] + "\"",
			0x4016 => "incorrect index in the list or the tuple; only the positive indexes are supported",
			0x4017 => $"the type \"{parameters[0]}\" cannot be created via the constructor",
			0x4018 => $"the abstract type \"{parameters[0]}\" can be created via the constructor"
				+ " but only if you explicitly specify the constructing type (which is not abstract)",
			0x4019 => "the source for the switch expression must have a finite-range numeric or a string type",
			0x401A => $"the tuple literal cannot contain more than {parameters[0]} items - use the external storage"
				+ " (such as the file) for the larger tuples (all the items have been set to null)",
			0x401B => parameters[0] ? $"cannot find the loop with the label {parameters[1]}"
				: $"the label {parameters[1]} is already defined in this location",
			0x401C => $"the identifier \"base\" is not defined in this location; if you meant using the base class members,"
				+ " you must explicitly place a member or a call after \"base\"",
			0x401D => $"the identifier \"base\" is not defined in this location; if you meant using the base class members,"
				+ " they do not exist here",
			0x401E => $"the identifier \"base\" is not defined in this location; if you meant using the base class members,"
				+ " they do not exist here (\"base\" means only the base class, not interface)",
			0x401F => $"the identifier \"base\" is not defined in this location; if you meant using the base class members,"
				+ " they do not exist in the static context",
			0x4020 => $"the function \"{parameters[0]}\" cannot be used in the delegate",
			0x4021 => $"the function \"{parameters[0]}\" is inaccessible from here",
			0x4022 => $"the function \"{parameters[0]}\" must have " + (parameters[1] == parameters[2]
				? parameters[1].ToString() : "from " + parameters[2].ToString() + " to " + parameters[1].ToString())
				+ " parameters",
			0x4023 => $"the function \"{parameters[0]}\" does not have overlaods with parameters",
			0x4024 => $"the function \"{parameters[0]}\" is not defined in this location;" +
				" the multiconst functions cannot call the external non-multiconst functions",
			0x4025 => $"the function \"{parameters[0]}\" cannot be called from this location;" +
				" the static functions cannot call non-static functions",
			0x4026 => parameters[0] ?? $"incompatibility between the type of the parameter of the call \"{parameters[1]}"
					+ "\" and the type of the parameter of the function \"" + parameters[2] + "\""
					+ (TypeEqualsToPrimitive(parameters[3], StringTypeName)
					? " - use an addition of zero-length string for this" : ""),
			0x4027 => parameters[0] ?? $"the conversion from the type \"{parameters[1]}\" to the type \""
				+ parameters[2] + "\" is possible only in the function return,"
				+ " not in the direct assignment and not in the call",
			0x4028 => "incompatibility between the type of the parameter of the call \""
				+ parameters[0] + "\" and all possible types of the parameter of the function (\""
				+ parameters[1] + "\")" + (parameters[2] == 1 && TypeEqualsToPrimitive(parameters[3], StringTypeName)
				? " - use an addition of zero-length string for this" : ""),
			0x4029 => $"the conversion from the type \"{parameters[0]}\" to any of the possible target types (\""
				+ parameters[1] + "\" is possible only in the function return,"
				+ " not in the direct assignment and not in the call",
			0x402A => "this function or lambda must return the value on all execution paths",
			0x402B => parameters[0] ?? "incompatibility between the type of the returning value \"" + parameters[1]
				+ "\" and the function return type \"" + parameters[2] + "\""
				+ (TypeEqualsToPrimitive(parameters[2], StringTypeName)
				? " - use an addition of zero-length string for this" : ""),
			0x402C => "cannot select the proper function from " + parameters[0] + " and " + parameters[1]
				+ " - specify the parameter types more explicitly",
			0x402D => "there is no applicable overload of the function \"" + parameters[0] + "\" in this location",
			0x402E => "all the applicable overloads of the function \"" + parameters[0]
				+ "\" have the limitations which this call does not pass",
			0x4030 => $"the property \"{parameters[0]}\" is inaccessible from here",
			0x4031 => $"the property \"{parameters[0]}\" is not defined in this location;" +
				" multiconst functions cannot use external properties",
			0x4032 => $"the property \"{parameters[0]}\" cannot be used from this location;" +
				" static functions cannot use non-static properties",
			0x4033 => $"the type \"{parameters[0]}\" does not contain member \"{parameters[1]}\"",
			0x4034 => $"the type \"{parameters[0]}\" does not have constructors with parameters",
			0x4035 => "the interface cannot have the automatic properties",
			0x4036 => throw new InvalidOperationException(),
			0x4037 => throw new InvalidOperationException(),
			0x4038 => "this call is forbidden",
			0x4039 => $"the property \"{parameters[0]}\" cannot be set from here",
			0x403A => $"the property \"{parameters[0]}\" is declared with \"init\" modifier so it can be set"
				+ " only in the initializer or constructor",
			0x403B => $"the property \"{parameters[0]}\" is at the same time declared with \"init\" modifier"
				+ " and static so it can be set only in the initializer",
			0x403C => "you must set the required properties - it is done with the square brackets",
			0x403D => $"the required property \"{parameters[0]}\" must be set during the construction",
			0x403E => "there must be a constant type here; variables at this place are temporarily unavailable",
			0x403F => "redundant property initializer - this class does not have so many open settable properties",
			0x4040 => "unexpected lambda expression here",
			0x4041 => "there is no overload of this function with the delegate parameter on this place",
			0x4042 => "incorrect list of the parameters of the lambda expression",
			0x4043 => $"incorrect parameter #{parameters[0]} of the lambda expression",
			0x4044 => "incorrect type of the lambda expression",
			0x4045 => $"this lambda must have {parameters[0]} parameters",
			0x4046 => $"this expression is not a function or a delegate, cannot call it",
			0x4050 => "this expression must be constant but it isn't",
			0x4051 => "this expression must be constant but it isn't; const functions are under development",
			0x4052 => "cannot assign a value to the constant",
			0x4053 => "the local constant must have a value",
			0x4054 => "the local constant declaration must not contain the other operators than the single assignment",
			0x4055 => "too deep constant definition tree",
			0x4056 => "this expression must be the type but it isn't",
			0x4057 => "this expression must be constant and implicitly convertible to the \"int\" type",
			0x4058 => "this expression is constant but it is too large or too small for such using",
			0x4060 => $"the constructor of the type \"{parameters[0]}\" must have " + (parameters[1] == parameters[2]
				? parameters[1].ToString() : "from " + parameters[2].ToString() + " to " + parameters[1].ToString())
				+ " parameters",
			0x4061 => parameters[0] ?? "incompatibility between the type of the parameter of the call \"" + parameters[1]
					+ "\" and the type of the parameter of the constructor \"" + parameters[2] + "\""
					+ (TypeEqualsToPrimitive(parameters[3], StringTypeName)
					? " - use an addition of zero-length string for this" : ""),
			0x4062 => "incompatibility between the type of the parameter of the call \""
				+ parameters[0] + "\" and all possible types of the parameter of the constructor (\""
				+ parameters[1] + "\")" + (parameters[2] == 1 && TypeEqualsToPrimitive(parameters[3], StringTypeName)
				? " - use an addition of zero-length string for this" : ""),
			0x4063 => "a loop detected while analyzing if all the required properties are initialized"
				+ " in the constructor the type \"" + parameters[0] + "\"; consider reordering the class members,"
				+ " especially placing the properties before the constructors",
			0x4070 => $"the property \"{parameters[0]}\" is get-only and cannot be set",
			0x4071 => "the type used for the variable declared with the \"using\" keyword"
				+ " must implement the IDisposable interface",
			0x4072 => $"the type \"{parameters[0]}\" does not implement the derived abstract member \"{parameters[1]}\"",
			0x4080 => $"the operator \"{parameters[0]}\" cannot be used in this context",
			0x4081 => $"the second operand of the operator \"{parameters[0]}\" must be of the type, convertible to int",
			0x4082 => "the index operator and the range operator work only with the positive numbers",
			0x4083 => "the first operand of the operators \"<<<\" and \">>>\" must be of the type byte, short char,"
				+ " short int, unsigned short int, char, int, unsigned int, long char, long int, unsigned long int,"
				+ " long long or unsigned long long",
			0x4084 => "the operator \"^^\" works only with the operands of the type, convertible to bool",
			0x4085 => "the overloaded operator must have either one or two operands",
			0x4086 => "the operator must have at least one operand of the same type as the type where it is placed",
			0x4087 => $"the operator \"{parameters[0]}\" must have the returning type \"{parameters[1]}\"",
			0x4088 => $"the operator \"{parameters[0]}\" must have one operand",
			0x4089 => $"the operator \"{parameters[0]}\" must have two operands",
			0x408A => $"the operator \"{parameters[0]}\" must be overloaded only together with the operator \""
				+ parameters[1] + "\"",
			0x4090 => "the recursive type cannot be value of itself",
			0x4091 => "cannot get type of the type",
			0x4092 => "the recursive type variable, property or constant cannot have the name \"typename\"",
			0x4093 => "the recursive type in the pattern matching must contain the variable declaration",
			0x4094 => $"the wrong value \"{parameters[0]}\" of the recursive type \"{parameters[1]}\"",
			0x40A0 => "the relational pattern matching can be only applied to the numbers",
			0x40A1 => $"the expression of the type \"{parameters[0]}\" cannot be matched with the pattern of the type \""
				+ parameters[1] + "\"",
			0x40A2 => $"the declaration patterns cannot be used with the operator \"{parameters[0]}\"",
			0x40A3 => $"the negative declaration patterns cannot be used with the operator \"{parameters[0]}\"",
			0x8000 => "the properties and the methods are static in the static class implicitly;" +
				" the word \"static\" is not necessary",
			0x8001 => "the semicolon in the end of the line with condition or cycle may easily be unnoticed" +
				" and lead to hard-catchable errors",
			0x8002 => "the syntax \"return;\" is deprecated; consider using \"return null;\" instead",
			0x8003 => "two \"list\" modifiers in a row; consider using the multi-dimensional list instead",
			0x8004 => "the count of the identical types in the tuple cannot be zero; it has been set to 1",
			0x8005 => "the unreachable code has been detected",
			0x8006 => "at present time the word \"internal\" does nothing because PL051 does not have multiple assemblies",
			0x8007 => "the variable is assigned to itself - are you sure this is not a mistake?",
			0x8008 => "the method \"" + parameters[0]
				+ "\" has the same parameter types as its base method with the same name but it also"
				+ " has the other significant differences such as the access modifier or the return type,"
				+ " so it cannot override that base method and creates a new one;"
				+ " if this is intentional, add the \"new\" keyword, otherwise fix the differences",
			0x8009 => "this expression, used with conditional constructions, is constant;" +
				" maybe you wanted to check equality of these values? - it is done with the operator \"==\"",
			0x800A => parameters[0] ?? "the type of the returning value \"" + parameters[1]
				+ "\" and the function return type \"" + parameters[2] + "\" are badly compatible, you may lost data",
			0x800B => "the constants are static implicitly; the word \"static\" is not necessary",
			0x800C => "redundant space(s)",
			0x800D => "missing indent(s) detected",
			0x800E => "redundant indent(s) detected",
			0x800F => $"too long line ({parameters[0]} characters are supported, actually {parameters[1]})",
			0x8010 => $"too long function ({parameters[0]} lines are supported, actually {parameters[1]})",
			0x8011 => "redundant empty line(s) detected",
			0x8012 => "the megaclasses are static implicitly; the word \"static\" is not necessary",
			0x8013 => "an attempt to create a god class detected (more than " + parameters[0] + " functions and/or operators);"
				+ " split it or replace the word \"Class\" with \"Megaclass\" (note that megaclasses are static)",
			0x8014 => "the name of the local number variable consists of one letter which is not i, j, k, n, x, y or z",
			0x8015 => "the name of the local string variable consists of one letter which is not s, x, y or z",
			0x8016 => "the name of the local type variable consists of one letter which is not T",
			0x8017 => "the name of the local non-number, non-string and non-type variable consists of one letter"
				+ " which is not x, y or z",
			0x8018 => "the name of the construction which is not type or local variable consists of one letter",
			0x8019 => "the name of the type is neither one capital letter \"T\", nor letter \"T\" and digits,"
				+ " nor letter \"T\" and an identifier that starts with another capital letter",
			0x801A => "the name of the non-type construction consists only of one letter and non-letters,"
				+ " the repetitions of one letter or the repetitions of one letter and non-letters",
			0x801B => "the name of the namespace, type, function, extent, constant, lambda, list of lambdas,"
				+ " dictionary of lambdas or non-private and non-protected property starts with lower case letter",
			0x801C => "type inside the type inside the type detected",
			0x801D => $"the functions \"{parameters[0]}\" and \"{parameters[1]}\" call each other in the indirect recursion;" +
				" processing of the indirect recursion is slow and may lead to hard-catchable bugs",
			0x801E => "the previous pattern has already processed all the possible variants of key; this one is redundant",
			0x801F => $"the operator combination \"{parameters[0]}\" and \"{parameters[1]}\" may work not as intended" +
				" - consider using parentheses for clarification",
			0x8020 => "if you wanted to create an optimized recursion," +
				" make so many parameters in the call as in the function, without \"params\"," +
				" otherwise the optimization will not work",
			0x8021 => "if you wanted to create an optimized recursion," +
				" place the call directly in the function core block, without any conditions, loops, try-catch or subblocks," +
				" otherwise the optimization will not work",
			0x8022 => throw new InvalidOperationException(),
			0x8023 => "the property \"" + parameters[0] + "\" has the same name as its base property with the same name" +
				" but it also has the significant differences such as the access modifier or the type," +
				" so it cannot override that base property and creates a new one;" +
				" if this is intentional, add the \"new\" keyword, otherwise fix the differences",
			0x8024 => "the duplication of the implemented interface detected; duplicated type is ignored",
			0x8025 => "the operators are static implicitly; the word \"static\" is not necessary",
			0x8026 => "the extern functions are private and static implicitly; these words are not necessary",
			0x9000 => "unexpected end of code reached; expected: single quote",
			0x9001 => "there must be a single character or a single escape-sequence in the single quotes",
			0x9002 => "unexpected end of code reached; expected: double quote",
			0x9003 => "classic string (not raw or verbatim) must be single-line; expected: double quote",
			0x9004 => "unexpected end of code reached; expected: " + parameters[0]
				+ " pairs \"double quote - reverse slash\" (starting with quote)",
			0x9005 => "unclosed comment in the end of code",
			0x9006 => $"unclosed {parameters[0]} nested comments in the end of code",
			0x9007 => "unpaired bracket; expected: }",
			0x9008 => "unpaired closing bracket",
			0x9009 => "using namespace is declared not at the beginning of the code",
			0x900A => "expected: identifier",
			0x900B => $"namespace \"{parameters[0]}\" is still not implemented, wait for next versions",
			0x900C => $"namespace \"{parameters[0]}\" is outdated, consider using {parameters[1]} instead",
			0x900D => $"namespace \"{parameters[0]}\" is reserved for next versions of PL051 and cannot be used",
			0x900E => $"\"{parameters[0]}\" is not a valid namespace",
			0x900F => $"using \"{parameters[0]}\" is already declared",
			0x9010 => "expected: end of the line",
			0x9011 => "unpaired brackets; expected: " + parameters[0],
			0x9012 => "at present time the abstract constructors are forbidden",
			0x9013 => $"this parameter must pass with the \"{parameters[0]}\" keyword",
			0x9014 => "too many sequential tabs (only 5 are supported)",
			0x9015 => "too many sequential whitespaces",
			0x9016 => "spaces instead of tabs at the line start",
			0x9017 => "too many indentation units (both present and missing indents) (only 5 are supported)",
			0x9018 => $"the IO namespace \"{parameters[0]}\" cannot be used outside of the IO context",
			0x9019 => $"the IO type \"{parameters[0]}\" cannot be used outside of the IO context",
			0x901A => "the assignment to the expression, other than the declaration or the single variable,"
				+ " cannot be used outside of the IO context",
			0x901B => "either condition without the core or \"else\" without the \"if\" detected",
			0x901C => $"the method \"{parameters[0]}\" cannot be used outside of the IO context",
			0x901D => "multiple actions per line are forbidden",
			0x901E => "the IO context can be introduced only inside the IO function",
			0x901F => throw new InvalidOperationException(),
			0x9020 => "only one nesting style is allowed without blocks: either a pure depth chain"
				+ " (nested if/loop/...) or a linear else-if chain - mixing them requires { }",
			0x9021 => "nested control flow without an enclosing block is not allowed. Add { } around the outer statement",
			0x9022 => $"the function, constructor or extent cannot have more than {parameters[0]} parameters",
			0xF000 => "compilation failed because of internal compiler error",
			0xF010 => $"the NuGet package {parameters[0]} does not exist (see under the \"Settings\" button)",
			0xF011 => $"the NuGet package {parameters[0]} has the wrong signature (see under the \"Settings\" button)",
			_ => throw new InvalidOperationException(),
		}));
	}
}
