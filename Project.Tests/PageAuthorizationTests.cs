using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Project.Web.Auth;
using Project.Web.Components.Pages;
using Project.Web.Components.Pages.Account;

namespace Project.Tests;

public class PageAuthorizationTests
{
    private static readonly Type[] DeliberatelyAnonymous = [typeof(Login), typeof(Error)];

    private static readonly Type[] RoutablePages = typeof(AppAuthentication).Assembly.GetTypes()
        .Where(type => type.GetCustomAttributes<RouteAttribute>().Any())
        .ToArray();

    public static TheoryData<Type> Pages => new(RoutablePages);

    [Theory]
    [MemberData(nameof(Pages))]
    public void EveryPageRequiresSignIn(Type page) =>
        Assert.NotEmpty(page.GetCustomAttributes<AuthorizeAttribute>());

    [Theory]
    [MemberData(nameof(Pages))]
    public void OnlyTheListedPagesAreAnonymous(Type page) =>
        Assert.Equal(
            DeliberatelyAnonymous.Contains(page),
            page.GetCustomAttributes<AllowAnonymousAttribute>().Any());

    [Fact]
    public void TheSweepFindsThePages() =>
        Assert.Contains(typeof(Home), RoutablePages);
}
