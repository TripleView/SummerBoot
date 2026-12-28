using System.Linq.Expressions;

namespace SummerBoot.Repository.ExpressionParser;

public class VisitorScope
{
    public ParameterExpression  ParameterExpression { get; set; }
    public VisitorScopeKind ScopeKind { get; set; }
}

public enum VisitorScopeKind
{
    GroupBy,
    Table
}
