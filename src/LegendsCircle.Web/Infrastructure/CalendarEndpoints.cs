using LegendsCircle.Core.Club;

namespace LegendsCircle.Web.Infrastructure;

public static class CalendarEndpoints
{
    /// <summary>GET /experiences/{slug}/calendar.ics, for members with an approved place. Anyone else gets a 404.</summary>
    public static void MapExperienceCalendar(this IEndpointRouteBuilder app) =>
        app.MapGet("/experiences/{slug}/calendar.ics", async (
            string slug, HttpContext context, IExperienceCatalog experiences, IBookings bookings, TimeProvider clock) =>
        {
            var culture = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var experience = await experiences.FindAsync(slug, culture, context.RequestAborted);
            if (experience?.StartsAtUtc is null
                || (await bookings.StateAsync(experience.Id, context.User.MemberId(), context.RequestAborted)).Status != BookingStatuses.Approved)
            {
                return Results.NotFound();
            }

            var url = $"{context.Request.Scheme}://{context.Request.Host}/experiences/{experience.Slug}";
            return Results.File(CalendarFile.Create(experience, url, clock.GetUtcNow()), CalendarFile.ContentType, $"{experience.Slug}.ics");
        }).RequireAuthorization();
}
