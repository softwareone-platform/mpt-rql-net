using Mpt.Rql;
using Rql.Tests.Integration.Core;
using Xunit;

namespace Rql.Tests.Integration.Tests.Functionality;

/// <summary>
/// A select is a list of property paths, optionally signed and grouped (<c>reference(id,name)</c>). Operators,
/// functions and pointers mean nothing there, so the request is rejected rather than half-applied.
/// </summary>
public class SelectExpressionValidationTests
{
    private static IRqlQueryable<Product, Product> Make() =>
        RqlFactory.Make<Product>(services => { }, rql =>
        {
            rql.Settings.Select.Implicit = RqlSelectModes.Core | RqlSelectModes.Primitive;
            rql.Settings.Select.Explicit = RqlSelectModes.All;
        });

    [Theory]
    // a comma typed in place of & ahead of an order: the right-hand side used to deselect reference.listDate
    [InlineData("reference,orders,orders=-reference.listDate", "eq")]
    [InlineData("reference,orders=reference.listDate", "eq")]
    [InlineData("id,eq(name,desc)", "eq")]
    [InlineData("id,ne(name,desc)", "ne")]
    [InlineData("id,gt(price,sellPrice)", "gt")]
    [InlineData("id,ge(price,sellPrice)", "ge")]
    [InlineData("id,lt(price,sellPrice)", "lt")]
    [InlineData("id,le(price,sellPrice)", "le")]
    [InlineData("id,like(name,abc)", "like")]
    [InlineData("id,ilike(name,abc)", "ilike")]
    [InlineData("id,in(name,(a,b))", "in")]
    [InlineData("id,out(name,(a,b))", "out")]
    [InlineData("id,not(name)", "not")]
    [InlineData("id,any(orders)", "any")]
    [InlineData("id,all(orders,eq(id,1))", "all")]
    [InlineData("id,or(name,desc)", "or")]
    [InlineData("id,self(name)", "self")]
    [InlineData("id,empty()", "empty")]
    [InlineData("id,null()", "null")]
    [InlineData("id,first(orders).id", "first")]
    [InlineData("reference(id,eq(name,desc))", "eq")]
    public void UnsupportedExpression_IsAValidationError(string select, string expression)
    {
        var result = Make().Transform(ProductRepository.Query(), new RqlRequest { Select = select });

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal("select:unsupported_expr", error.Code);
        Assert.Equal($"Expression '{expression}' is not permitted in select.", error.Message);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("id,name,reference.name")]
    [InlineData("-*,id")]
    [InlineData("+id,-name")]
    [InlineData("id,reference(id,name)")]
    [InlineData("-name,reference(name)")]
    [InlineData("and(id,name)")]
    [InlineData("-(name,desc)")]
    [InlineData("id,")]
    [InlineData("id,,name")]
    public void PropertyPaths_AreAccepted(string select)
    {
        var result = Make().Transform(ProductRepository.Query(), new RqlRequest { Select = select });

        Assert.True(result.IsSuccess, string.Join("; ", result.Errors.Select(e => e.Message)));
    }
}
