using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RaWMVC.Areas.Identity.Data;
using RaWMVC.Data;
using RaWMVC.Data.Entities;

namespace RaWMVC.Seeders;

public static class UserSeeder
{
    public static async Task<RaWMVCUser> CreateUserAsync(
        UserManager<RaWMVCUser> userManager,
        RaWDbContext dbContext,
        RaWMVCUser profile,
        string password,
        string? role)
    {
        var user = await userManager.FindByNameAsync(
            profile.UserName!);

        if (user == null)
        {
            user = profile;

            if (string.IsNullOrWhiteSpace(user.Email) || await userManager.FindByEmailAsync(user.Email) != null)
                throw new InvalidOperationException("Missing or duplicate demo email.");

            var result = await userManager.CreateAsync(
                user, password);

            EnsureSuccess(result);

            Console.WriteLine($"Created user: {user.UserName}");
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            if (!await userManager.IsInRoleAsync(user, role))
            {
                var result = await userManager.AddToRoleAsync(
                    user, role);

                EnsureSuccess(result);
            }
        }

        await EnsureDefaultLibraryAsync(
            userManager, dbContext, user);

        return user;
    }

    public static async Task EnsureDefaultLibraryAsync(
        UserManager<RaWMVCUser> userManager,
        RaWDbContext dbContext,
        RaWMVCUser user)
    {
        ReadingList? readingList = null;

        if (user.CurrentListId.HasValue)
        {
            readingList = await dbContext.ReadingLists
                .FirstOrDefaultAsync(r =>
                    r.ReadingListsId == user.CurrentListId.Value
                    && r.UserId == user.Id);
        }

        readingList ??= await dbContext.ReadingLists
            .FirstOrDefaultAsync(r =>
                r.UserId == user.Id &&
                r.Name == "Current List");

        if (readingList == null)
        {
            readingList = new ReadingList
            {
                ReadingListsId = Guid.NewGuid(),
                UserId = user.Id,
                Name = "Current List"
            };

            dbContext.ReadingLists.Add(readingList);

            await dbContext.SaveChangesAsync();
        }

        if (user.CurrentListId != readingList.ReadingListsId)
        {
            user.CurrentListId = readingList.ReadingListsId;

            EnsureSuccess(
                await userManager.UpdateAsync(user));
        }

        var libraryExists = await dbContext.Libraries
            .AnyAsync(l =>
                l.UserId == user.Id &&
                l.ReadingListsId == readingList.ReadingListsId &&
                l.StoryId == null);

        if (!libraryExists)
        {
            var library = new Library
            {
                Id = Guid.NewGuid().ToString(),
                UserId = user.Id,
                StoryId = null,
                ReadingListsId = readingList.ReadingListsId,
                InMyLibrary = true,
                IsInReadingList = true
            };

            dbContext.Libraries.Add(library);

            await dbContext.SaveChangesAsync();
        }
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ",
                    result.Errors.Select(e => e.Description)));
        }
    }
}
