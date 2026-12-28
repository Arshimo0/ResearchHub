using System.Globalization;
using FluentValidation;
using ResearchHub.Application.Auth;
using ResearchHub.Application.Common;
using ResearchHub.Application.Notes;
using ResearchHub.Application.Papers;
using ResearchHub.Application.Projects;
using ResearchHub.Application.ResearchTasks;
using ResearchHub.Domain.Enums;
using Xunit;

namespace ResearchHub.UnitTests.Common;

public class ValidationMessagesTests
{
    public ValidationMessagesTests()
    {
        ValidationMessages.Configure();
    }

    private static string Message<T>(IValidator<T> validator, T instance, string property) =>
        validator.Validate(instance).Errors.First(e => e.PropertyName == property).ErrorMessage;

    [Fact]
    public void A_missing_value_says_which_field_is_required()
    {
        Assert.Equal("Name is required.",
            Message(new CreateProjectRequestValidator(), new CreateProjectRequest("", ""), "Name"));
        Assert.Equal("Display name is required.",
            Message(new RegisterRequestValidator(), new RegisterRequest("ana@example.com", "", "Password123!"), "DisplayName"));
        Assert.Equal("User is required.",
            Message(new AddMemberRequestValidator(), new AddMemberRequest(Guid.Empty, ProjectRole.Member), "UserId"));
        Assert.Equal("Note is required.",
            Message(new CreateNoteRequestValidator(), new CreateNoteRequest(""), "Content"));
    }

    [Fact]
    public void Text_that_is_too_long_states_the_limit_using_friendly_field_names()
    {
        Assert.Equal("Name can be at most 200 characters.",
            Message(new CreateProjectRequestValidator(), new CreateProjectRequest(new string('a', 201), ""), "Name"));

        Assert.Equal("DOI or URL can be at most 500 characters.",
            Message(new UpdatePaperRequestValidator(),
                new UpdatePaperRequest("Title", "", "", null, new string('a', 501), null), "DoiOrUrl"));

        Assert.Equal("PDF link can be at most 500 characters.",
            Message(new UpdatePaperRequestValidator(),
                new UpdatePaperRequest("Title", "", "", null, null, new string('a', 501)), "PdfReference"));
    }

    [Fact]
    public void Password_and_email_rules_read_naturally()
    {
        var validator = new RegisterRequestValidator();

        Assert.Equal("Password must be at least 8 characters.",
            Message(validator, new RegisterRequest("ana@example.com", "Ana", "1234"), "Password"));
        Assert.Equal("Enter a valid email address.",
            Message(validator, new RegisterRequest("not-an-email", "Ana", "Password123!"), "Email"));
    }

    [Fact]
    public void An_unknown_enum_value_is_reported_by_field_name()
    {
        var request = new CreateResearchTaskRequest("Title", "", (TaskPriority)99, null, null, null);

        Assert.Equal("Priority is not one of the allowed values.",
            Message(new CreateResearchTaskRequestValidator(), request, "Priority"));
    }

    [Fact]
    public void Messages_do_not_depend_on_the_language_of_the_machine()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("de-DE");

            Assert.Equal("Name is required.",
                Message(new CreateProjectRequestValidator(), new CreateProjectRequest("", ""), "Name"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}