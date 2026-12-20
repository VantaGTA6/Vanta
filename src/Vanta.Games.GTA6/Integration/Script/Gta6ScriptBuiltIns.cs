// Ported from OpenSix (GPL-3.0), commit 609db7b6, src/OpenSix.Core/Formats/Gta6/Gta6ScriptBuiltIns.cs. See NOTICE.md.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Vanta.Games.GTA6.Integration.Names;
using System.Buffers.Binary;
using System.Globalization;

namespace Vanta.Games.GTA6.Integration.Script;

/// <summary>
/// Names for the script VM's built-in class methods: the .NET member names their case-sensitive joaat hashes are
/// matched against, and the line format of a user's built-in method table. OpenSix's reader that scans the game
/// executable for the method registrations is deliberately not ported.
/// </summary>
public static class Gta6ScriptBuiltIns
{
    // .NET member names, matched to the registered hashes.
    static readonly string[] MemberNames =
    [
        ".ctor", "Add", "AddDays", "AddEventHandler", "AddHours", "AddMilliseconds", "AddMinutes", "AddMonths", "AddYears", "And",
        "Cancel", "Clear", "Collect", "Combine", "Compare", "CompareExchange", "CompareTo", "Concat", "Contains", "ContainsKey",
        "Copy", "CopyTo", "CreateDelegate", "CreateInstance", "CreateLinkedTokenSource", "Decrement", "Dispose", "Duration",
        "EnsureCapacity", "Equals", "Exchange", "Exit", "Finalize", "FindEntry", "Format", "FromDays", "FromHours",
        "FromMilliseconds", "FromMinutes", "FromResult", "FromSeconds", "Get", "GetAddMethod", "GetCustomAttributes",
        "GetElementType", "GetEnumUnderlyingType", "GetEnumerator", "GetEvent", "GetEvents", "GetField", "GetFields",
        "GetGenericArguments", "GetGenericTypeDefinition", "GetGetMethod", "GetHashCode", "GetInterface", "GetInterfaces",
        "GetInvocationList", "GetMember", "GetMembers", "GetMethod", "GetMethods", "GetNames", "GetNestedTypes", "GetParameters",
        "GetProperties", "GetProperty", "GetRemoveMethod", "GetSetMethod", "GetType", "GetTypeFromHandle", "GetUnderlyingType",
        "GetUninitializedObject", "GetValue", "GetValues", "Increment", "IndexOf", "Insert", "Invoke", "IsAssignableFrom",
        "IsDefined", "IsEntered", "IsInfinity", "IsInstanceOfType", "IsNaN", "IsNegativeInfinity", "IsNullOrEmpty",
        "IsNullOrWhiteSpace", "IsPositiveInfinity", "IsSubclassOf", "MakeArrayType", "MakeByRefType", "MoveNext", "Negate",
        "NewGuid", "Next", "NextDouble", "Or", "Parse", "Remove", "RemoveAt", "RemoveEventHandler", "Replace", "Reset", "Reverse",
        "Run", "Set", "SetAll", "SetCanceled", "SetStateMachine", "SetValue", "Split", "StartsWith", "Substring", "Subtract",
        "SuppressFinalize", "ToBoolean", "ToByte", "ToByteArray", "ToCharArray", "ToDouble", "ToInt16", "ToInt32", "ToInt64",
        "ToLower", "ToObject", "ToSByte", "ToSingle", "ToString", "ToUInt16", "ToUInt32", "ToUInt64", "ToUpper", "Trim", "TrimEnd",
        "TrimExcess", "TrimStart", "TryEnter", "TryGetValue", "TryParse", "WhenAll", "WhenAny", "get_BaseType", "get_Chars",
        "get_CompletedTask", "get_Count", "get_Current", "get_Date", "get_Day", "get_DayOfWeek", "get_DayOfYear", "get_Days",
        "get_DeclaringType", "get_DefaultValue", "get_Entry", "get_EventHandlerType", "get_FieldType", "get_FullName",
        "get_HasDefaultValue", "get_Hour", "get_Hours", "get_Id", "get_IsAbstract", "get_IsAlive", "get_IsArray", "get_IsByRef",
        "get_IsCanceled", "get_IsCancellationRequested", "get_IsClass", "get_IsCompleted", "get_IsCompletedSuccessfully",
        "get_IsConstructedGenericType", "get_IsEnum", "get_IsFaulted", "get_IsFinal", "get_IsFixedSize", "get_IsGenericType",
        "get_IsGenericTypeDefinition", "get_IsIn", "get_IsInitOnly", "get_IsInterface", "get_IsNested", "get_IsOptional",
        "get_IsOut", "get_IsPrimitive", "get_IsPublic", "get_IsReadOnly", "get_IsRetval", "get_IsStatic", "get_IsSynchronized",
        "get_IsValueType", "get_IsVirtual", "get_IsVisible", "get_Item", "get_Key", "get_Keys", "get_Length", "get_MemberType",
        "get_Method", "get_Millisecond", "get_Milliseconds", "get_Minute", "get_Minutes", "get_Month", "get_Name", "get_None",
        "get_Now", "get_ParameterType", "get_Position", "get_PropertyType", "get_ReturnParameter", "get_ReturnType", "get_Second",
        "get_Seconds", "get_Status", "get_SyncRoot", "get_Target", "get_TimeOfDay", "get_Today", "get_Token", "get_TotalDays",
        "get_TotalHours", "get_TotalMilliseconds", "get_TotalMinutes", "get_TotalSeconds", "get_Value", "get_Values", "get_Year",
        "op_Addition", "op_Equality", "op_GreaterThan", "op_GreaterThanOrEqual", "op_Inequality", "op_LessThan",
        "op_LessThanOrEqual", "op_Subtraction", "set_Item", "set_Key", "set_Target", "set_Value",
    ];

    static readonly Lazy<Dictionary<uint, string>> NamesByHash = new(() =>
    {
        var names = new Dictionary<uint, string>();
        foreach (var name in MemberNames)
            names.TryAdd(NameHash.JoaatExact(name), name);
        return names;
    });

    /// <summary>The .NET member name whose case-sensitive joaat is <paramref name="hash"/>, or null.</summary>
    public static string? NameOf(uint hash) => NamesByHash.Value.GetValueOrDefault(hash);

    /// <summary>The header line of a built-in method table.</summary>
    public const string Header = "class\tmethod\thash\tname\treturn\targs\tresults";

    /// <summary>One record as a table line: tab separated <c>class method hash name return args results</c>, the hash and
    /// return type id in hex.</summary>
    public static string ToLine(Gta6ScriptBuiltInMethod method) => string.Join('\t',
        method.Class.ToString(CultureInfo.InvariantCulture), method.Index.ToString(CultureInfo.InvariantCulture),
        method.NameHash.ToString("X8", CultureInfo.InvariantCulture), method.Name ?? "", method.ReturnType.ToString("X8", CultureInfo.InvariantCulture),
        method.Arguments.ToString(CultureInfo.InvariantCulture), method.Results.ToString(CultureInfo.InvariantCulture));
}
