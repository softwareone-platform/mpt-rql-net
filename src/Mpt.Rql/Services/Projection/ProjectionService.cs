using Mpt.Rql.Abstractions;
using Mpt.Rql.Abstractions.Argument;
using Mpt.Rql.Abstractions.Argument.Pointer;
using Mpt.Rql.Abstractions.Binary;
using Mpt.Rql.Abstractions.Collection;
using Mpt.Rql.Abstractions.Group;
using Mpt.Rql.Abstractions.Result;
using Mpt.Rql.Abstractions.Unary;
using Mpt.Rql.Services.Context;
using RqlTerm = Mpt.Rql.Parsers.Linear.Core.Constants.RqlTerm;

namespace Mpt.Rql.Services.Projection;

internal sealed class ProjectionService<TView> : RqlService, IProjectionService<TView>
{
    private readonly IQueryContext<TView> _context;
    private readonly IRqlParser _parser;
    private readonly IProjectionGraphBuilder<TView> _graphBuilder;

    public ProjectionService(IQueryContext<TView> context, IRqlParser parser, IProjectionGraphBuilder<TView> graphBuilder)
    {
        _context = context;
        _parser = parser;
        _graphBuilder = graphBuilder;
    }

    protected override string ErrorPrefix => "select";

    public void Process(string? projection)
    {
        if (string.IsNullOrEmpty(projection))
            return;

        if (!TryParse(_parser, projection, out var node, out var parseError))
        {
            _context.AddError(parseError!);
            return;
        }

        if (FindUnsupported(node) is { } unsupported)
        {
            _context.AddError(Error.Validation(
                $"Expression '{GetTerm(unsupported)}' is not permitted in select.",
                MakeErrorCode("unsupported_expr")));
            return;
        }

        _graphBuilder.TraverseRqlExpression(_context.Graph, node);
    }

    // A select is a list of property paths: constants (signed, dotted or *) joined by and, and grouped under a
    // property or a sign (reference(id,name), -(name,desc)). Operators, functions and pointers select nothing, and
    // traversing them as paths would apply parts of them, such as the right-hand side of an eq.
    private static RqlExpression? FindUnsupported(RqlExpression expression) => expression switch
    {
        RqlConstant => null,
        RqlAnd or RqlGenericGroup => ((RqlGroup)expression).Items?.Select(FindUnsupported).FirstOrDefault(t => t != null),
        _ => expression
    };

    // the term the client wrote, so the error points at the text of the request
    private static string GetTerm(RqlExpression expression) => expression switch
    {
        RqlOr => RqlTerm.Or,
        RqlNot => RqlTerm.Not,
        RqlListIn => RqlTerm.ListIn,
        RqlListOut => RqlTerm.ListOut,
        RqlEqual => RqlTerm.Equal,
        RqlNotEqual => RqlTerm.NotEqual,
        RqlGreaterThan => RqlTerm.GreaterThan,
        RqlGreaterThanOrEqual => RqlTerm.GreaterThanOrEqual,
        RqlLessThan => RqlTerm.LessThan,
        RqlLessThanOrEqual => RqlTerm.LessThanOrEqual,
        RqlLike => RqlTerm.Like,
        RqlLikeCaseInsensitive => RqlTerm.LikeCaseInsensitive,
        RqlAny => RqlTerm.Any,
        RqlAll => RqlTerm.All,
        RqlSelf => RqlTerm.Self,
        RqlNull => RqlTerm.Null,
        RqlEmpty => RqlTerm.Empty,
        RqlMemberAccess { Inner: var inner } => GetTerm(inner),
        RqlGenericGroup group => group.Name,
        _ => expression.GetType().Name
    };
}
