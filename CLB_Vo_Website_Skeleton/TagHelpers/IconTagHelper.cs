using CLBVo.Helpers;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace CLBVo.TagHelpers;

/// <summary>
/// Thẻ &lt;icon name="save" size="16" /&gt; → SVG Lucide inline, đơn sắc (màu theo chữ xung quanh).
/// Mặc định ẩn với trình đọc màn hình (aria-hidden); truyền label="..." nếu icon đứng một mình.
/// </summary>
[HtmlTargetElement("icon", TagStructure = TagStructure.WithoutEndTag)]
public class IconTagHelper : TagHelper
{
    [HtmlAttributeName("name")]
    public string Name { get; set; } = "";

    [HtmlAttributeName("size")]
    public int Size { get; set; } = 18;

    [HtmlAttributeName("label")]
    public string? Label { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var inner = IconData.Get(Name);
        if (inner == null)
        {
            output.SuppressOutput();
            return;
        }

        var extraClass = output.Attributes["class"]?.Value?.ToString();

        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("xmlns", "http://www.w3.org/2000/svg");
        output.Attributes.SetAttribute("width", Size);
        output.Attributes.SetAttribute("height", Size);
        output.Attributes.SetAttribute("viewBox", "0 0 24 24");
        output.Attributes.SetAttribute("fill", "none");
        output.Attributes.SetAttribute("stroke", "currentColor");
        output.Attributes.SetAttribute("stroke-width", "2");
        output.Attributes.SetAttribute("stroke-linecap", "round");
        output.Attributes.SetAttribute("stroke-linejoin", "round");
        output.Attributes.SetAttribute("class", string.IsNullOrWhiteSpace(extraClass) ? "ic" : "ic " + extraClass);

        if (string.IsNullOrWhiteSpace(Label))
        {
            output.Attributes.SetAttribute("aria-hidden", "true");
            output.Attributes.SetAttribute("focusable", "false");
        }
        else
        {
            output.Attributes.SetAttribute("role", "img");
            output.Attributes.SetAttribute("aria-label", Label);
        }

        output.Content.SetHtmlContent(inner);
    }
}
