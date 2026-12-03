using StockFlow.SharedKernel.Results;

namespace StockFlow.SharedKernel.UnitTests;

public class ResultTests
{
    private static readonly Error SomeError = Error.BusinessRule("Test.Failed", "It failed.");

    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.Error);
    }

    [Fact]
    public void Failure_CarriesTheError()
    {
        var result = Result.Failure(SomeError);

        Assert.True(result.IsFailure);
        Assert.Equal(SomeError, result.Error);
    }

    [Fact]
    public void Error_ConvertsImplicitlyToAFailedResult()
    {
        Result result = SomeError;

        Assert.True(result.IsFailure);
        Assert.Equal(SomeError, result.Error);
    }

    [Fact]
    public void GenericSuccess_CarriesTheValue()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void GenericFailure_HasNoValue()
    {
        Result<int> result = SomeError;

        Assert.True(result.IsFailure);
        Assert.Equal(SomeError, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Theory]
    [InlineData(ErrorKind.Validation)]
    [InlineData(ErrorKind.NotFound)]
    [InlineData(ErrorKind.Conflict)]
    [InlineData(ErrorKind.BusinessRule)]
    public void ErrorFactories_SetTheKind(ErrorKind kind)
    {
        var error = kind switch
        {
            ErrorKind.Validation => Error.Validation("C", "M"),
            ErrorKind.NotFound => Error.NotFound("C", "M"),
            ErrorKind.Conflict => Error.Conflict("C", "M"),
            _ => Error.BusinessRule("C", "M"),
        };

        Assert.Equal(kind, error.Kind);
    }
}
