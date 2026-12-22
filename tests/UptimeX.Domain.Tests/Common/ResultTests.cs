using UptimeX.Domain.Common;

namespace UptimeX.Domain.Tests.Common;

public sealed class ResultTests
{
    [Fact]
    public void Success_NonGeneric_ExposesSuccessWithoutError()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Success_Generic_CarriesValue()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_Generic_ExposesErrorAndValueThrows()
    {
        var error = Error.NotFound();

        var result = Result.Failure<string>(error);

        Assert.True(result.IsFailure);
        Assert.False(result.IsSuccess);
        Assert.Same(error, result.Error);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void Failure_NonGeneric_DoesNotThrow()
    {
        var error = Error.Validation("name", "O nome é obrigatório.");

        var result = Result.Failure(error);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("validation_error", result.Error.Code);
        Assert.Contains("name", result.Error.Errors.Keys);
        Assert.Equal(["O nome é obrigatório."], result.Error.Errors["name"]);
    }

    [Fact]
    public void ErrorFactories_MapTypesAndMessages()
    {
        var validation = Error.Validation(
            "Dados inválidos.",
            new Dictionary<string, string[]> { ["url"] = ["URL inválida."] });
        var notFound = Error.NotFound();
        var conflict = Error.Conflict("group_name_conflict", "Já existe um grupo com este nome.");

        Assert.Equal(ErrorType.Validation, validation.Type);
        Assert.Equal(["URL inválida."], validation.Errors["url"]);
        Assert.Equal(ErrorType.NotFound, notFound.Type);
        Assert.Equal("O recurso solicitado não foi encontrado.", notFound.Message);
        Assert.Equal(ErrorType.Conflict, conflict.Type);
        Assert.Equal("group_name_conflict", conflict.Code);
        Assert.Empty(conflict.Errors);
    }

    [Fact]
    public void ErrorNone_HasNoErrors()
    {
        Assert.Empty(Error.None.Errors);
        Assert.Equal("none", Error.None.Code);
    }
}

public sealed class UnauthorizedResultTests
{
    [Fact]
    public void Unauthorized_CreatesErrorWithCodeAndType()
    {
        var error = Error.Unauthorized("invalid_credentials", "Credenciais inválidas.");

        Assert.Equal(ErrorType.Unauthorized, error.Type);
        Assert.Equal("invalid_credentials", error.Code);
        Assert.Equal("Credenciais inválidas.", error.Message);
    }

    [Fact]
    public void Failure_WithUnauthorized_DoesNotThrow()
    {
        var result = Result.Failure<string>(Error.Unauthorized("invalid_refresh_token", "Sessão inválida."));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }
}
