using Microsoft.EntityFrameworkCore;
using Packbuilder.Dto.Create;
using Packbuilder.Dto.ModpackDtos;
using Packbuilder.Interfaces;
using Packbuilder.Models;
using Packbuilder.Models.enums;

namespace Packbuilder.Services
{
    public class SuggestionService(PackbuilderContext context) : ISuggestionService   
    {
        public async Task<SuggestionDto?> GetSuggestionById(int suggestionId)
        {
            Suggestion? suggestion = await context.Suggestions.Include(s => s.User).Include(s => s.Modpack).SingleOrDefaultAsync(s => s.Id == suggestionId) ?? throw new Exception($"Suggestion with id {suggestionId} not found");

            return new(suggestion);
        }
        
        public async Task<int> CreateSuggestionAsync(int userId, CreateSuggestionDto body, int modpackId)
        {
            User? user = await context.Users.SingleOrDefaultAsync(u => u.Id == userId) ?? throw new Exception("Could not create suggestion because user does not exist");

            Modpack? currentModpack = await context.Modpacks.
                Include(m => m.Versions.OrderByDescending(v => v.Iteration).Take(1))
                    .SingleOrDefaultAsync(m => m.Id == modpackId);
            
            Suggestion? existingSuggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.UserId == userId && s.ModpackId == modpackId);
            
            if(currentModpack is null || existingSuggestion is not null)
            {
                throw new Exception("Could not create a new suggestion because the modpack it was created for doesn't exist or because this user already has a suggestion for this modpack.");
            }

            ModpackVersion latestVersion = currentModpack.Versions.First();

            Suggestion suggestion = Suggestion.CreateSuggestion(currentModpack, user, latestVersion, body); 
            
            context.Suggestions.Add(suggestion);
            await context.SaveChangesAsync();

            return suggestion.Id;
        }
        
        public async Task UpdateSuggestionAsync(CreateSuggestionDto body, int suggestionId)
        {
            Suggestion? suggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId)
                ?? throw new Exception($"Could not update suggestion with id {suggestionId} because it doesn't exist");

            suggestion.Memo = body.Memo;

            if(body.GameVersion != suggestion.GameVersion || body.ModLoader != suggestion.ModLoader)
            {
                suggestion.State = SuggestionState.Unverified;
            }

            suggestion.GameVersion = body.GameVersion;
            suggestion.ModLoader = body.ModLoader;
            
            context.Suggestions.Update(suggestion);
            await context.SaveChangesAsync();
            
            return;
        }

        public async Task DeleteSuggestionAsync(int suggestionId)
        {   
            Suggestion? suggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId)
                ?? throw new Exception($"Could not delete suggestion with id {suggestionId} because it doesn't exist");

            context.RemoveRange(suggestion);
            await context.SaveChangesAsync();

            return;
        }

        public async Task OutdateSuggestions(int modpackId, ModpackVersion latestVersion)
        {
            Modpack? modpack = await context.Modpacks.SingleOrDefaultAsync(m => m.Id == modpackId);

            if (modpack is null)
            {
                return;
            }

            List<Suggestion>? suggestions = await context.Suggestions.Where(s => s.ModpackId == modpack.Id).ToListAsync();

            if (suggestions is null || suggestions.Count == 0)
            {
                return;
            }

            foreach (Suggestion suggestion in suggestions)
            {
                if(suggestion.VersionId != latestVersion.Id || suggestion.VersionIteration != latestVersion.Iteration)
                {
                    suggestion.State = SuggestionState.Unverified;
                    context.Suggestions.Update(suggestion);
                }
            }

            await context.SaveChangesAsync();

            return;
        }

        public async Task MarkConflictsAsync(List<Modification> conflictingModifications)
        {   
            foreach (Modification modification in conflictingModifications)
            {
                modification.ConflictState = ConflictState.Conflicting;
                context.Update(modification);
            }

            await context.SaveChangesAsync();

            return;
        }

        public async Task UpdateSuggestionState(int suggestionId, SuggestionState newState)
        {
            Suggestion? suggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId)
                ?? throw new Exception("Suggestion state for suggestion with id:{suggestionId} couldn't be updated because it doesn't exist.");

            suggestion.State = newState;
            context.Suggestions.Update(suggestion);
            await context.SaveChangesAsync();

            return;
        }
    }
}