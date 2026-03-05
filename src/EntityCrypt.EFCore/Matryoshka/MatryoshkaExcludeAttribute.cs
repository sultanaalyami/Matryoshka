namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// استثناء كيان (موديل) بالكامل من تشفير Matryoshka.
/// ضعه على الكلاس الذي لا تريد تشفير جدوله أو حقوله.
/// <example>
/// <code>
/// [MatryoshkaExclude]
/// public class AuditLog
/// {
///     public int Id { get; set; }
///     public string Message { get; set; }
/// }
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class MatryoshkaExcludeAttribute : Attribute
{
}

/// <summary>
/// استثناء حقل محدد من تشفير Matryoshka.
/// <example>
/// <code>
/// public class Customer
/// {
///     public int Id { get; set; }
///     
///     [MatryoshkaExcludeProperty]
///     public string Status { get; set; } // لن يتم تشفير هذا الحقل
/// }
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class MatryoshkaExcludePropertyAttribute : Attribute
{
}
