using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace CinemaTicketingSystem;

// ============================================================================
// Module 1: Security (PIC: Yong Qiyuan)
// Password input with show/hide button + label + validation message.
// Usage:  <password-input for="Password" />
// ============================================================================
[HtmlTargetElement("password-input", TagStructure = TagStructure.WithoutEndTag)]
public class PasswordInputTagHelper(IHtmlGenerator gen) : TagHelper
{
    [HtmlAttributeName("for")]
    public ModelExpression For { get; set; } = null!;

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var label = gen.GenerateLabel(ViewContext, For.ModelExplorer, For.Name, null, new { @class = "form-label" });
        var input = gen.GeneratePassword(ViewContext, For.ModelExplorer, For.Name, null, new { @class = "form-control", autocomplete = "off" });
        var message = gen.GenerateValidationMessage(ViewContext, For.ModelExplorer, For.Name, null, null, null);
        var id = input.Attributes["id"];

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "mb-3");

        output.Content.AppendHtml(label);
        output.Content.AppendHtml("<div class=\"input-group\">");
        output.Content.AppendHtml(input);
        output.Content.AppendHtml($"<button type=\"button\" class=\"btn btn-outline-secondary\" data-toggle-password=\"#{id}\" tabindex=\"-1\"><i class=\"bi bi-eye\"></i></button>");
        output.Content.AppendHtml("</div>");
        if (message != null) output.Content.AppendHtml(message);
    }
}
