namespace SourceTutor.Tests;

/// <summary>ASP.NET Core（Razor Pages）のテスト用ソース。</summary>
public static class AspNetTestData
{
    public const string WebProject = """
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <RootNamespace>SampleWeb</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Authentication.OpenIdConnect" Version="10.0.0" />
  </ItemGroup>
</Project>
""";

    public const string LaunchSettings = """
{
  "profiles": {
    "http": {
      "commandName": "Project",
      "launchBrowser": true,
      "applicationUrl": "http://localhost:5190",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
""";

    public const string ProgramContent = """
using SampleWeb.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.AddScoped<SlipService>();

var app = builder.Build();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.Run();
""";

    /// <summary>一覧ページ。@page / @model / @inject / セクション / タグヘルパーを一通り含む。</summary>
    public const string SlipListPage = """
@page
@model SampleWeb.Pages.Expense.SlipListModel
@inject SampleWeb.Infrastructure.SlipService Slips
@{
    ViewData["Title"] = "伝票一覧";
}
@* ここはコメント。@page と書いてあっても指示ではない *@
<h1>@Model.Title</h1>
<form method="post" asp-page="./SlipList">
    <label asp-for="Keyword">検索</label>
    <input asp-for="Keyword" />
    <button type="submit" asp-page-handler="Search">検索</button>
</form>
<partial name="_Grid" />
@section Scripts {
    <script src="~/js/site.js"></script>
}
""";

    public const string SlipListPageModel = """
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SampleWeb.Pages.Expense;

/// <summary>伝票一覧の処理。</summary>
public class SlipListModel : PageModel
{
    public string Title { get; set; } = "伝票一覧";

    [BindProperty]
    public string? Keyword { get; set; }

    public void OnGet()
    {
    }

    public IActionResult OnPostSearch()
    {
        return Page();
    }
}
""";

    public const string LayoutPage = """
<!DOCTYPE html>
<html lang="ja">
<head>
    <title>@ViewData["Title"]</title>
    <link rel="stylesheet" href="~/css/site.css" />
</head>
<body>
    <main>@RenderBody()</main>
    @await RenderSectionAsync("Scripts", required: false)
</body>
</html>
""";

    public const string ViewImports = """
@using SampleWeb
@namespace SampleWeb.Pages
@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
""";

    public const string SlipService = """
namespace SampleWeb.Infrastructure;

/// <summary>伝票の読み書きをまとめたサービス。</summary>
public sealed class SlipService
{
    public IEnumerable<string> List() => new[] { "A", "B" };
}
""";

    public const string SiteCss = """
body { font-family: system-ui; }
""";

    public const string SiteJs = """
document.addEventListener('DOMContentLoaded', () => { console.log('ready'); });
""";

    /* ---------------- ⑦ 定義の更新に使う、公式ドキュメントの抜粋 ---------------- */

    public const string RazorDoc = """
---
title: Razor syntax reference for ASP.NET Core
ms.date: 10/10/2024
---
# Razor syntax reference

## Razor code blocks

Razor code blocks start with `@` and are enclosed by `{}`.

## Directives

Razor directives are represented by implicit expressions with reserved keywords following the `@` symbol.

### `@attribute`

The `@attribute` directive adds the given attribute to the class of the generated page or view.

### `@model`

*This scenario only applies to MVC views and Razor Pages (.cshtml).*

The `@model` directive specifies the type of the model passed to a page or view.

### `@page`

The `@page` directive has different effects depending on the type of the file where it appears.

## Directive attributes

### `@bind`

*This scenario only applies to Razor components (.razor).*

Data binding in components is accomplished with the `@bind` attribute.

## Templated Razor delegates

Not a directive.
""";

    public const string TagHelperDoc = """
## Built-in ASP.NET Core Tag Helpers

**[Anchor](xref:mvc/views/tag-helpers/builtin-th/anchor-tag-helper)**

**[Form](xref:mvc/views/working-with-forms#the-form-tag-helper)**

**[Partial](xref:mvc/views/tag-helpers/builtin-th/partial-tag-helper)**
""";

    public const string MiddlewareDoc = """
# ASP.NET Core Middleware

## Middleware order

Some text with a table that is not the built-in list.

Middleware | Description
--- | ---
[Something](xref:x) | Not the built-in table.

## Built-in middleware

The latest release of ASP.NET Core includes the following middleware.

Middleware | Description | UI stack | Order
--- | --- | --- | ---
[Antiforgery](xref:security/anti-request-forgery) | Provides anti-request-forgery support. | All | After authentication and authorization.
[Static Files](xref:fundamentals/static-files) | Provides support for serving static files. | All | Terminal if a request matches a file.
[Endpoint Routing.](xref:fundamentals/routing) | Routes requests. | All | Before endpoints.

## Additional resources

Nothing here.
""";

    public const string ReleasesJson = """
{
  "releases-index": [
    {
      "channel-version": "10.0",
      "latest-release": "10.0.12",
      "latest-release-date": "2026-09-08",
      "support-phase": "active",
      "release-type": "lts",
      "eol-date": "2028-11-14"
    },
    {
      "channel-version": "7.0",
      "latest-release": "7.0.20",
      "latest-release-date": "2024-05-28",
      "support-phase": "eol",
      "release-type": "sts",
      "eol-date": "2024-05-14"
    }
  ]
}
""";
}
