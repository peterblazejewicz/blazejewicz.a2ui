using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;

internal static class ComposerE2ePayloads
{
    private const string BasicV10CatalogId = A2UiProtocol.BasicCatalogIdV10;

    public static string BuildInteractiveFormJson(string renderId) =>
        """
        {
          "type": "RENDER_A2UI",
          "renderId": "__RENDER_ID__",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"form1","catalogId":"__CATALOG_ID__"}},
            {"version":"1.0","updateDataModel":{"surfaceId":"form1","path":"/","value":{"name":"Ada"}}},
            {"version":"1.0","updateComponents":{"surfaceId":"form1","components":[
              {"id":"root","component":"Column","children":["tf1","btn1"]},
              {"id":"tf1","component":"TextField","label":"Name","value":{"@path":"/name"}},
              {"id":"btn1","component":"Button","child":"btn1Label","action":{"event":{"name":"save","context":{"name":{"@path":"/name"}}}}},
              {"id":"btn1Label","component":"Text","text":"Save"}
            ]}}
          ]
        }
        """
            .Replace("__RENDER_ID__", renderId, StringComparison.Ordinal)
            .Replace("__CATALOG_ID__", BasicV10CatalogId, StringComparison.Ordinal);

    public static string BuildAll18ComponentsRenderJson(string renderId) =>
        """
        {
          "type": "RENDER_A2UI",
          "renderId": "__RENDER_ID__",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"all18","catalogId":"__CATALOG_ID__"}},
            {"version":"1.0","updateDataModel":{"surfaceId":"all18","path":"/","value":{"text":"Hello","checked":true,"choice":["a"],"date":"2026-12-26","slider":50}}},
            {"version":"1.0","updateComponents":{"surfaceId":"all18","components":[
              {"id":"root","component":"Column","children":["card1","row1","list1","tabs1","modal1","div1","tf1","cb1","cp1","dt1","sl1","btn1"]},
              {"id":"card1","component":"Card","child":"cardText"},
              {"id":"cardText","component":"Text","text":"All 18 Basic Catalog Components"},
              {"id":"row1","component":"Row","children":["icon1","img1","vid1","aud1"]},
              {"id":"icon1","component":"Icon","name":"star"},
              {"id":"img1","component":"Image","url":"data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=","description":"1px"},
              {"id":"vid1","component":"Video","url":"https://example.com/v.mp4"},
              {"id":"aud1","component":"AudioPlayer","url":"https://example.com/a.mp3"},
              {"id":"list1","component":"List","children":["li1"]},
              {"id":"li1","component":"Text","text":"List item"},
              {"id":"tabs1","component":"Tabs","tabs":[{"title":"Tab 1","child":"tabBody1"}]},
              {"id":"tabBody1","component":"Text","text":"Tab body"},
              {"id":"modal1","component":"Modal","trigger":"modalTrigger","content":"modalContent"},
              {"id":"modalTrigger","component":"Button","child":"modalTrigLabel","action":{"event":{"name":"noop"}}},
              {"id":"modalTrigLabel","component":"Text","text":"Open Modal"},
              {"id":"modalContent","component":"Text","text":"Modal body"},
              {"id":"div1","component":"Divider"},
              {"id":"tf1","component":"TextField","label":"Text","value":{"@path":"/text"}},
              {"id":"cb1","component":"CheckBox","label":"Agree","value":{"@path":"/checked"}},
              {"id":"cp1","component":"ChoicePicker","label":"Pick","options":[{"label":"A","value":"a"}],"value":{"@path":"/choice"}},
              {"id":"dt1","component":"DateTimeInput","label":"Date","enableDate":true,"value":{"@path":"/date"}},
              {"id":"sl1","component":"Slider","label":"Volume","min":0,"max":100,"value":{"@path":"/slider"}},
              {"id":"btn1","component":"Button","child":"btn1Label","action":{"event":{"name":"submit"}}},
              {"id":"btn1Label","component":"Text","text":"Submit"}
            ]}}
          ]
        }
        """
            .Replace("__RENDER_ID__", renderId, StringComparison.Ordinal)
            .Replace("__CATALOG_ID__", BasicV10CatalogId, StringComparison.Ordinal);
}
