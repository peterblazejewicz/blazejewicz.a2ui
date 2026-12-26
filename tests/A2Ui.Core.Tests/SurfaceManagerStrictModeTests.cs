using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SurfaceManagerStrictModeTests
{
    private static readonly SurfaceManagerOptions s_strict = new()
    {
        ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError,
    };
    private static readonly SurfaceManagerOptions s_lenient = new()
    {
        ErrorHandlingMode = A2UiErrorHandlingMode.Lenient,
    };
    private static readonly SurfaceManagerOptions s_reportOnly = new()
    {
        ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly,
    };

    private static A2UiMessage CreateMsg(string surfaceId) =>
        new()
        {
            Version = "v0.9",
            CreateSurface = new CreateSurface { SurfaceId = surfaceId, CatalogId = "basic" },
        };

    [Fact]
    public void Process_DuplicateCreate_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));

        var ex = Assert.Throws<A2UiMessageValidationException>(() => sm.Process(CreateMsg("main")));

        Assert.Contains("Duplicate createSurface", ex.Message);
        Assert.Contains("main", ex.Message);
    }

    [Fact]
    public void Process_DuplicateCreate_LenientMode_NoThrow()
    {
        var sm = new SurfaceManager(options: s_lenient);
        sm.Process(CreateMsg("main"));

        // No throw — lenient path is preserved when StrictMode is false
        sm.Process(CreateMsg("main"));

        Assert.NotNull(sm.GetSurface("main"));
    }

    [Theory]
    [InlineData(A2UiErrorHandlingMode.ThrowOnError)]
    [InlineData(A2UiErrorHandlingMode.Lenient)]
    [InlineData(A2UiErrorHandlingMode.ReportOnly)]
    public void Process_DeleteUnknownSurface_IsSilentNoOp(A2UiErrorHandlingMode mode)
    {
        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = mode });
        var reported = new List<RendererToAgentMessage>();
        bool deletedFired = false;
        sm.ErrorReported += (_, err) => reported.Add(err);
        sm.SurfaceDeleted += (_, _) => deletedFired = true;

        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "ghost" },
            }
        );

        Assert.Empty(reported);
        Assert.False(deletedFired);
    }

    [Fact]
    public void Process_DeleteActiveSurface_RaisesDeletedAndAllowsRecreation()
    {
        var sm = new SurfaceManager(options: s_strict);
        var deletedIds = new List<string>();
        sm.SurfaceDeleted += (_, args) => deletedIds.Add(args.Surface.SurfaceId);

        sm.Process(CreateMsg("main"));
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new DeleteSurface { SurfaceId = "main" },
            }
        );

        Assert.Equal(["main"], deletedIds);
        Assert.Null(sm.GetSurface("main"));

        sm.Process(CreateMsg("main"));
        Assert.NotNull(sm.GetSurface("main"));
    }

    [Fact]
    public void Process_UpdateComponentsUnknownSurface_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateComponents = new UpdateComponents
                    {
                        SurfaceId = "ghost",
                        Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("hi") }],
                    },
                }
            )
        );

        Assert.Contains("updateComponents", ex.Message);
        Assert.Contains("ghost", ex.Message);
    }

    [Fact]
    public void Process_UpdateComponentsMissingRoot_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateComponents = new UpdateComponents
                    {
                        SurfaceId = "main",
                        // Intentionally no component with id "root" — spec violation.
                        Components = [new TextComponent { Id = "only", Text = DynamicValue.FromString("hi") }],
                    },
                }
            )
        );

        Assert.Contains("no 'root' component", ex.Message);
    }

    [Fact]
    public void Process_UpdateDataModelUnknownSurface_StrictMode_Throws()
    {
        var sm = new SurfaceManager(options: s_strict);

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateDataModel = new UpdateDataModel
                    {
                        SurfaceId = "ghost",
                        Path = "/x",
                        Value = JsonSerializer.SerializeToElement(1),
                    },
                }
            )
        );

        Assert.Contains("updateDataModel", ex.Message);
        Assert.Contains("ghost", ex.Message);
    }

    [Fact]
    public void Process_UpdateDataModelMalformedPath_StrictMode_ThrowsWithInner()
    {
        var sm = new SurfaceManager(options: s_strict);
        sm.Process(CreateMsg("main"));
        // Seed a scalar that can't be traversed through.
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            sm.Process(
                new A2UiMessage
                {
                    Version = "v0.9",
                    UpdateDataModel = new UpdateDataModel
                    {
                        SurfaceId = "main",
                        Path = "/user/name",
                        Value = JsonSerializer.SerializeToElement("Bob"),
                    },
                }
            )
        );

        Assert.Contains("updateDataModel", ex.Message);
        Assert.IsType<JsonException>(ex.InnerException);
    }

    [Fact]
    public void Process_UpdateDataModelMalformedPath_LenientMode_LogsAndContinues()
    {
        var sm = new SurfaceManager(options: s_lenient);
        sm.Process(CreateMsg("main"));
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user",
                    Value = JsonSerializer.SerializeToElement("Alice"),
                },
            }
        );

        // Lenient: malformed update is swallowed, previous scalar survives.
        sm.Process(
            new A2UiMessage
            {
                Version = "v0.9",
                UpdateDataModel = new UpdateDataModel
                {
                    SurfaceId = "main",
                    Path = "/user/name",
                    Value = JsonSerializer.SerializeToElement("Bob"),
                },
            }
        );

        Assert.Equal("Alice", sm.GetSurface("main")!.DataModel.Resolve(DynamicValue.FromPath("/user")));
    }

    [Fact]
    public void Process_DuplicateCreate_ReportOnlyMode_EmitsErrorWithoutThrowing()
    {
        var sm = new SurfaceManager(options: s_reportOnly);
        var reported = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reported.Add(err);
        sm.Process(CreateMsg("main"));

        sm.Process(CreateMsg("main"));

        RendererToAgentMessage err = Assert.Single(reported);
        Assert.NotNull(err.Error);
        Assert.Equal(A2UiErrorCodes.IntegrityError, err.Error!.Code);
        Assert.Equal("main", err.Error.SurfaceId);
    }

    [Fact]
    public void A2UiDiagnostic_ToWireError_EnforcesSurfaceIdAndFunctionCallIdMutualExclusivity()
    {
        var surfaceDiag = new A2UiDiagnostic
        {
            Code = A2UiErrorCodes.ValidationFailed,
            Message = "bad field",
            Version = A2UiProtocolVersion.V10,
            SurfaceId = "s1",
            Path = "/components/0/text",
        };
        RendererToAgentMessage surfaceWire = surfaceDiag.ToWireError();
        Assert.Equal(A2UiProtocol.Version10, surfaceWire.Version);
        Assert.Equal("s1", surfaceWire.Error?.SurfaceId);
        Assert.Null(surfaceWire.Error?.FunctionCallId);
        Assert.Equal("/components/0/text", surfaceWire.Error?.Path);

        var callDiag = new A2UiDiagnostic
        {
            Code = A2UiErrorCodes.InvalidFunctionCall,
            Message = "bad call",
            Version = A2UiProtocolVersion.V091,
            SurfaceId = "ignored-when-call-id-set",
            FunctionCallId = "call-1",
        };
        RendererToAgentMessage callWire = callDiag.ToWireError(A2UiProtocolVersion.V10);
        Assert.Equal(A2UiProtocol.Version10, callWire.Version);
        Assert.Null(callWire.Error?.SurfaceId);
        Assert.Equal("call-1", callWire.Error?.FunctionCallId);
    }

    [Fact]
    public void A2UiProcessResult_OkAndFail_ReportExpectedState()
    {
        Assert.True(A2UiProcessResult.Ok.Succeeded);
        Assert.Empty(A2UiProcessResult.Ok.Diagnostics);
        Assert.Null(A2UiProcessResult.Ok.ToWireError());
        Assert.Same(A2UiProcessResult.Ok, A2UiProcessResult.Fail([]));

        var diag = new A2UiDiagnostic
        {
            Code = A2UiErrorCodes.DataError,
            Message = "bad path",
            SurfaceId = "s1",
        };
        A2UiProcessResult fail = A2UiProcessResult.Fail(diag);
        Assert.False(fail.Succeeded);
        Assert.Single(fail.Diagnostics);
        Assert.Equal(A2UiErrorCodes.DataError, fail.ToWireError()?.Error?.Code);
    }

    [Fact]
    public void SurfaceManagerOptions_TransitionalBooleans_MapToErrorHandlingMode()
    {
        var opts = new SurfaceManagerOptions();
        Assert.Equal(A2UiErrorHandlingMode.ThrowOnError, opts.ErrorHandlingMode);

        opts.StrictMode = false;
        Assert.Equal(A2UiErrorHandlingMode.Lenient, opts.ErrorHandlingMode);

        opts.ReportErrorsOnly = true;
        Assert.Equal(A2UiErrorHandlingMode.ReportOnly, opts.ErrorHandlingMode);

        opts.ReportErrorsOnly = false;
        Assert.Equal(A2UiErrorHandlingMode.Lenient, opts.ErrorHandlingMode);

        opts.ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError;
        Assert.True(opts.StrictMode);
        Assert.False(opts.ReportErrorsOnly);
    }
}
