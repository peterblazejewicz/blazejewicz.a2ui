using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Capabilities;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class A2UiActionSerializerTests
{
    private static readonly DateTimeOffset s_fixedTimestamp = new(2026, 4, 15, 10, 30, 0, TimeSpan.Zero);
    private static readonly string s_fixedTimestampWire = s_fixedTimestamp.ToString("O", CultureInfo.InvariantCulture);

    [Fact]
    public void UserActionEventArgs_DefaultContext_IsEmptyFrozenDictionary()
    {
        var args = new UserActionEventArgs
        {
            SurfaceId = "s1",
            ComponentId = "btn_submit",
            ActionName = "submit",
        };

        Assert.Same(FrozenDictionary<string, JsonElement>.Empty, args.Context);
        Assert.Empty(args.Context);
        Assert.Null(args.CatalogId);
        Assert.Null(args.UserMessage);
    }

    [Fact]
    public void Serialize_V09_EmptyContext_RoundTripsAndOmitsV10Fields()
    {
        Surface surface = CreateSurface("s09", A2UiProtocolVersion.V09, A2UiProtocol.BasicCatalogIdV09);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s09",
            ComponentId = "btn_ok",
            ActionName = "confirm",
            CatalogId = "https://example.com/custom-catalog",
            UserMessage = "User confirmed",
        };

        object envelope = A2UiActionSerializer.BuildMessage(args, surface, s_fixedTimestamp);
        Assert.IsType<ClientToServerMessage>(envelope);

        string json = A2UiActionSerializer.Serialize(args, surface, s_fixedTimestamp);

        using (var doc = JsonDocument.Parse(json))
        {
            Assert.Equal(A2UiProtocol.Version09, doc.RootElement.GetProperty("version").GetString());
            JsonElement actionEl = doc.RootElement.GetProperty("action");
            Assert.Equal("confirm", actionEl.GetProperty("name").GetString());
            Assert.Equal("s09", actionEl.GetProperty("surfaceId").GetString());
            Assert.Equal("btn_ok", actionEl.GetProperty("sourceComponentId").GetString());
            Assert.Equal(s_fixedTimestampWire, actionEl.GetProperty("timestamp").GetString());
            Assert.Equal(JsonValueKind.Object, actionEl.GetProperty("context").ValueKind);
            Assert.Empty(actionEl.GetProperty("context").EnumerateObject());
            Assert.False(actionEl.TryGetProperty("userMessage", out _));
            Assert.False(actionEl.TryGetProperty("catalogId", out _));
        }

        ClientToServerMessage? roundTripped = JsonSerializer.Deserialize(
            json,
            A2UiJsonUtilities.V09Context.ClientToServerMessage
        );
        Assert.NotNull(roundTripped);
        roundTripped.Validate();
        Assert.Equal(A2UiProtocol.Version09, roundTripped.Version);
        Assert.NotNull(roundTripped.Action);
        Assert.Equal("confirm", roundTripped.Action.Name);
        Assert.Equal("s09", roundTripped.Action.SurfaceId);
        Assert.Equal("btn_ok", roundTripped.Action.SourceComponentId);
        Assert.Equal(s_fixedTimestampWire, roundTripped.Action.Timestamp);
        Assert.Equal(JsonValueKind.Object, roundTripped.Action.Context.ValueKind);
        Assert.Empty(roundTripped.Action.Context.EnumerateObject());
    }

    [Fact]
    public void Serialize_V091_TypedContext_RoundTripsAllValueTypes()
    {
        Surface surface = CreateSurface("s091", A2UiProtocolVersion.V091, A2UiProtocol.BasicCatalogIdV091);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s091",
            ComponentId = "btn_save",
            ActionName = "save_item",
            Context = CreateTypedContext(),
        };

        object envelope = A2UiActionSerializer.BuildMessage(args, surface, s_fixedTimestamp);
        Assert.IsType<ClientToServerMessage>(envelope);

        string json = A2UiActionSerializer.Serialize(args, surface, s_fixedTimestamp);
        ClientToServerMessage? roundTripped = JsonSerializer.Deserialize(
            json,
            A2UiJsonUtilities.V09Context.ClientToServerMessage
        );

        Assert.NotNull(roundTripped);
        roundTripped.Validate();
        Assert.Equal(A2UiProtocol.Version091, roundTripped.Version);
        Assert.NotNull(roundTripped.Action);
        AssertTypedContext(roundTripped.Action.Context);
    }

    [Fact]
    public void Serialize_V10_TypedContextAndV10Fields_RoundTripsAndPreservesCatalogOverride()
    {
        const string CustomCatalogId = "https://example.com/custom-catalog/v1";
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = "btn_submit",
            ActionName = "submit_form",
            Context = CreateTypedContext(),
            CatalogId = CustomCatalogId,
            UserMessage = "Submitted the booking form",
        };

        object envelope = A2UiActionSerializer.BuildMessage(args, surface, s_fixedTimestamp);
        Assert.IsType<RendererToAgentMessage>(envelope);

        string json = A2UiActionSerializer.Serialize(args, surface, s_fixedTimestamp);
        RendererToAgentMessage? roundTripped = JsonSerializer.Deserialize(
            json,
            A2UiJsonUtilities.V10Context.RendererToAgentMessage
        );

        Assert.NotNull(roundTripped);
        roundTripped.Validate();
        Assert.Equal(A2UiProtocol.Version10, roundTripped.Version);
        Assert.NotNull(roundTripped.Action);
        Assert.Equal("submit_form", roundTripped.Action.Name);
        Assert.Equal("s10", roundTripped.Action.SurfaceId);
        Assert.Equal("btn_submit", roundTripped.Action.SourceComponentId);
        Assert.Equal(CustomCatalogId, roundTripped.Action.CatalogId);
        Assert.Equal("Submitted the booking form", roundTripped.Action.UserMessage);
        Assert.Equal(s_fixedTimestampWire, roundTripped.Action.Timestamp);
        Assert.NotNull(roundTripped.Action.Context);
        AssertTypedContext(roundTripped.Action.Context);
    }

    [Fact]
    public void Serialize_V10_DefaultCatalogAndNullUserMessage_OmitsOptionalPropertiesAndWritesEmptyContext()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = "btn_cancel",
            ActionName = "cancel",
            CatalogId = A2UiProtocol.BasicCatalogIdV10,
        };

        string json = A2UiActionSerializer.Serialize(args, surface, s_fixedTimestamp);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(A2UiProtocol.Version10, doc.RootElement.GetProperty("version").GetString());
        JsonElement actionEl = doc.RootElement.GetProperty("action");
        Assert.False(actionEl.TryGetProperty("catalogId", out _));
        Assert.False(actionEl.TryGetProperty("userMessage", out _));
        Assert.Equal(JsonValueKind.Object, actionEl.GetProperty("context").ValueKind);
        Assert.Empty(actionEl.GetProperty("context").EnumerateObject());
    }

    [Fact]
    public void BuildV09Message_OnV10Surface_UsesVersion091()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = "btn_ping",
            ActionName = "ping",
        };

        ClientToServerMessage message = A2UiActionSerializer.BuildV09Message(args, surface, s_fixedTimestamp);
        Assert.Equal(A2UiProtocol.Version091, message.Version);
        Assert.NotNull(message.Action);
        Assert.Equal("ping", message.Action.Name);
    }

    [Fact]
    public void BuildV10Message_ClonesContextEntriesBeforeSourceDocumentDisposed()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        RendererToAgentMessage message;
        using (var sourceDoc = JsonDocument.Parse("""{"nested":{"flag":true}}"""))
        {
            var transientContext = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["nested"] = sourceDoc.RootElement.GetProperty("nested"),
            };

            var args = new UserActionEventArgs
            {
                SurfaceId = "s10",
                ComponentId = "btn_clone",
                ActionName = "clone_test",
                Context = transientContext,
            };

            message = A2UiActionSerializer.BuildV10Message(args, surface, s_fixedTimestamp);
        }

        Assert.NotNull(message.Action?.Context);
        Assert.True(message.Action.Context["nested"].GetProperty("flag").GetBoolean());
    }

    [Fact]
    public void BuildV10Message_MissingRequiredActionFields_ThrowsValidationException()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = string.Empty,
            ActionName = string.Empty,
        };

        Assert.Throws<A2UiMessageValidationException>(() =>
            A2UiActionSerializer.BuildV10Message(args, surface, s_fixedTimestamp)
        );
    }

    [Fact]
    public void Serialize_DefaultTimestamp_ProducesValidRoundTripIso8601Timestamp()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = "btn_now",
            ActionName = "now",
        };

        DateTimeOffset before = DateTimeOffset.UtcNow.AddSeconds(-1);
        RendererToAgentMessage message = A2UiActionSerializer.BuildV10Message(args, surface);
        DateTimeOffset after = DateTimeOffset.UtcNow.AddSeconds(1);

        Assert.NotNull(message.Action);
        Assert.True(
            DateTimeOffset.TryParseExact(
                message.Action.Timestamp,
                "O",
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTimeOffset parsed
            )
        );
        Assert.InRange(parsed, before, after);
    }

    [Theory]
    [InlineData(A2UiProtocolVersion.V09)]
    [InlineData(A2UiProtocolVersion.V091)]
    [InlineData(A2UiProtocolVersion.V10)]
    public void BuildDataModelMetadata_WhenSendDataModelFalse_ReturnsEmptyDictionary(A2UiProtocolVersion version)
    {
        Surface surface = CreateSurface("s1", version, catalogId: null, sendDataModel: false);
        using (var doc = JsonDocument.Parse("""{"name":"Ada"}"""))
        {
            surface.DataModel.SetSnapshot(doc.RootElement);
        }

        Dictionary<string, JsonElement> metadata = A2UiActionSerializer.BuildDataModelMetadata(surface);
        Assert.Empty(metadata);
    }

    [Fact]
    public void BuildDataModelMetadata_V10_WhenSendDataModelTrue_EmitsRendererDataModel()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10, sendDataModel: true);
        using (var doc = JsonDocument.Parse("""{"user":"Ada","count":3}"""))
        {
            surface.DataModel.SetSnapshot(doc.RootElement);
        }

        Dictionary<string, JsonElement> metadata = A2UiActionSerializer.BuildDataModelMetadata(surface);

        Assert.Single(metadata);
        Assert.True(metadata.TryGetValue(A2UiActionSerializer.RendererDataModelMetadataKey, out JsonElement payload));
        Assert.False(metadata.TryGetValue(A2UiActionSerializer.ClientDataModelMetadataKey, out _));

        RendererDataModel? deserialized = JsonSerializer.Deserialize(
            payload,
            A2UiJsonUtilities.V10Context.RendererDataModel
        );
        Assert.NotNull(deserialized);
        Assert.Equal(A2UiProtocol.Version10, deserialized.Version);
        Assert.True(deserialized.Surfaces.TryGetValue("s10", out JsonElement surfaceModel));
        Assert.Equal("Ada", surfaceModel.GetProperty("user").GetString());
        Assert.Equal(3, surfaceModel.GetProperty("count").GetInt32());
    }

    [Theory]
    [InlineData(A2UiProtocolVersion.V09, A2UiProtocol.Version09)]
    [InlineData(A2UiProtocolVersion.V091, A2UiProtocol.Version091)]
    public void BuildDataModelMetadata_V09Family_WhenSendDataModelTrue_EmitsClientDataModel(
        A2UiProtocolVersion version,
        string expectedWireVersion
    )
    {
        Surface surface = CreateSurface("s09", version, catalogId: null, sendDataModel: true);
        using (var doc = JsonDocument.Parse("""{"email":"ada@example.com","accepted":true}"""))
        {
            surface.DataModel.SetSnapshot(doc.RootElement);
        }

        Dictionary<string, JsonElement> metadata = A2UiActionSerializer.BuildDataModelMetadata(surface);

        Assert.Single(metadata);
        Assert.True(metadata.TryGetValue(A2UiActionSerializer.ClientDataModelMetadataKey, out JsonElement payload));
        Assert.False(metadata.TryGetValue(A2UiActionSerializer.RendererDataModelMetadataKey, out _));

        ClientDataModel? deserialized = JsonSerializer.Deserialize(
            payload,
            A2UiJsonUtilities.V09Context.ClientDataModel
        );
        Assert.NotNull(deserialized);
        Assert.Equal(expectedWireVersion, deserialized.Version);
        Assert.True(deserialized.Surfaces.TryGetValue("s09", out JsonElement surfaceModel));
        Assert.Equal("ada@example.com", surfaceModel.GetProperty("email").GetString());
        Assert.True(surfaceModel.GetProperty("accepted").GetBoolean());
    }

    [Fact]
    public void Methods_NullArguments_ThrowArgumentNullException()
    {
        Surface surface = CreateSurface("s10", A2UiProtocolVersion.V10, A2UiProtocol.BasicCatalogIdV10);
        var args = new UserActionEventArgs
        {
            SurfaceId = "s10",
            ComponentId = "btn",
            ActionName = "click",
        };

        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildMessage(null!, surface));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildMessage(args, null!));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildV10Message(null!, surface));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildV10Message(args, null!));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildV09Message(null!, surface));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildV09Message(args, null!));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.Serialize(null!, surface));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.Serialize(args, null!));
        Assert.Throws<ArgumentNullException>(() => A2UiActionSerializer.BuildDataModelMetadata(null!));
    }

    private static Surface CreateSurface(
        string surfaceId,
        A2UiProtocolVersion version,
        string? catalogId,
        bool sendDataModel = false
    ) =>
        new(surfaceId, catalogId)
        {
            Version = version,
            SendDataModel = sendDataModel,
        };

    private static Dictionary<string, JsonElement> CreateTypedContext()
    {
        using var doc = JsonDocument.Parse(
            """
            {
                "label": "Reserve",
                "count": 42,
                "price": 19.5,
                "confirmed": true,
                "details": {
                    "room": "suite",
                    "nights": 2
                }
            }
            """
        );

        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            result[prop.Name] = prop.Value.Clone();
        }

        return result;
    }

    private static void AssertTypedContext(Dictionary<string, JsonElement> context)
    {
        Assert.Equal("Reserve", context["label"].GetString());
        Assert.Equal(42, context["count"].GetInt32());
        Assert.Equal(19.5, context["price"].GetDouble());
        Assert.True(context["confirmed"].GetBoolean());
        JsonElement details = context["details"];
        Assert.Equal(JsonValueKind.Object, details.ValueKind);
        Assert.Equal("suite", details.GetProperty("room").GetString());
        Assert.Equal(2, details.GetProperty("nights").GetInt32());
    }

    private static void AssertTypedContext(JsonElement context)
    {
        Assert.Equal(JsonValueKind.Object, context.ValueKind);
        Assert.Equal("Reserve", context.GetProperty("label").GetString());
        Assert.Equal(42, context.GetProperty("count").GetInt32());
        Assert.Equal(19.5, context.GetProperty("price").GetDouble());
        Assert.True(context.GetProperty("confirmed").GetBoolean());
        JsonElement details = context.GetProperty("details");
        Assert.Equal(JsonValueKind.Object, details.ValueKind);
        Assert.Equal("suite", details.GetProperty("room").GetString());
        Assert.Equal(2, details.GetProperty("nights").GetInt32());
    }
}
