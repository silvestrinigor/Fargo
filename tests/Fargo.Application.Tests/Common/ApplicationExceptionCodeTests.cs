using Fargo.Application.Common.Exceptions;
using Fargo.Application.Exceptions.ServiceAccounts;
using Fargo.Application.Exceptions.Stock;
using Fargo.Core.Common;

namespace Fargo.Application.Tests.Common;

public class ApplicationExceptionCodeTests
{
    [Fact]
    public void InvalidSortField_ShouldReportTheFieldAndTheAllowedOnes()
    {
        var ex = new InvalidSortFieldFargoApplicationException("colour", ["name", "createdAt"]);

        Assert.Equal(FargoErrorCodes.RequestSortFieldInvalid, ex.Code);
        Assert.Equal("colour", ex.Field);
        Assert.Equal(["name", "createdAt"], ex.AllowedFields);
    }

    [Fact]
    public void ServiceAccountClientIdUnavailable_ShouldBeAConflictWithItsCode()
    {
        var ex = new ServiceAccountClientIdUnavailableFargoApplicationException("robot");

        Assert.Equal(FargoErrorCodes.ServiceAccountClientIdInUse, ex.Code);
        Assert.Equal(FargoErrorType.Conflict, ex.ErrorType);
        Assert.Equal("robot", ex.ClientId);
    }

    [Fact]
    public void StockInsufficient_ShouldKeepItsValuesAndEnglishDetail()
    {
        var container = Guid.NewGuid();
        var article = Guid.NewGuid();

        var ex = new StockInsufficientFargoApplicationException(container, article, available: 2, needed: 5);

        Assert.Equal(FargoErrorCodes.StockInsufficient, ex.Code);
        Assert.Equal(FargoErrorType.InvalidOperation, ex.ErrorType);
        Assert.Equal(2, ex.Available);
        Assert.Equal(5, ex.Needed);
        Assert.Equal($"Container '{container}' holds 2 of article '{article}', but 5 are needed.", ex.Message);
    }

    [Fact]
    public void CodedConstructor_ShouldKeepTheCodeMessageAndType()
    {
        var ex = new FargoApplicationException(FargoErrorCodes.IdempotencyKeyEmpty, "detail", FargoErrorType.InvalidOperation);

        Assert.Equal(FargoErrorCodes.IdempotencyKeyEmpty, ex.Code);
        Assert.Equal("detail", ex.Message);
        Assert.Equal(FargoErrorType.InvalidOperation, ex.ErrorType);
    }
}
