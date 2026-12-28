using System;
using System.Collections.Generic;
using SqlParser.Net.Ast.Expression;

namespace SummerBoot.Repository.ExpressionParser;

public class VisitorContext
{
    public Type GroupKeyType { get; set; }

    public List<SqlExpression> GroupByColumns { get; set; } = new List<SqlExpression>();
}