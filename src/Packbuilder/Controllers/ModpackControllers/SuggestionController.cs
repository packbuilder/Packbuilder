using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Packbuilder.Attributes;
using Packbuilder.Dto.Create;
using Packbuilder.Dto.ModpackDtos;
using Packbuilder.Events;
using Packbuilder.Interfaces;
using Packbuilder.Jobs;
using Packbuilder.Models;
using Packbuilder.Models.enums;
using Packbuilder.RateLimits;
using StackExchange.Redis;

namespace Packbuilder.Controllers.ModpackControllers
{
    [ApiController]
    [Route("modpacks/{modpackId}/suggestions")]
    public class SuggestionController(PackbuilderContext context, ISuggestionService suggestionService, IConnectionMultiplexer redis, IEventDispatcher eventDispatcher, IPaginationService paginationService) : ControllerBase
    {
        [RateLimit(RateLimitBuckets.ModpackRead)]
        [HttpGet("{id:int}")]
        [EndpointName("GetSuggestion")]
        public async Task<ActionResult<SuggestionDto>> GetSuggestion([FromRoute] int modpackId, [FromRoute] int id)
        {
            Suggestion? suggestion = await context.Suggestions.Include(s => s.User).Include(s => s.Modpack).ThenInclude(m => m.User).Include(s => s.Modifications).ThenInclude(m => m.Mod).SingleOrDefaultAsync(s => s.ModpackId == modpackId && s.Id == id);

            if (suggestion is null)
            {
                return NotFound();
            }

            SuggestionDto suggestionDto = new(suggestion);

            return Ok(suggestionDto);
        }

        [RateLimit(RateLimitBuckets.ModpackRead)]
        [HttpGet]
        [EndpointName("GetModpackSuggestions")]
        public async Task<ActionResult<List<SuggestionDto>>> GetModpackSuggestions([FromRoute] int modpackId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string searchQuery = "", [FromQuery] string? filter = null)
        {
            IQueryable<Suggestion> query = context.Suggestions.Include(s => s.User).Include(s => s.Modpack)
                .Include(s => s.Modifications)
                    .ThenInclude(m => m.Mod)
                        .Where(s => s.ModpackId == modpackId && EF.Functions.ILike(s.User.Name, $"%{searchQuery}%"));

            if(Enum.TryParse<SuggestionState>(filter, out var suggestionState) && Enum.IsDefined(suggestionState))
            {
                query = query.Where(s => s.State == suggestionState);
            }

            PaginatedResponse<Suggestion> paginatedResponse = await paginationService.GetPaginatedData(query, page, pageSize);

            return Ok(new PaginatedResponse<SuggestionDto>()
            {
                Items = [.. paginatedResponse.Items.Select(s => new SuggestionDto(s))],
                Page = paginatedResponse.Page,
                TotalItems = paginatedResponse.TotalItems,
                TotalPages = paginatedResponse.TotalPages,
                PageSize = paginatedResponse.PageSize
            });
        }

        [RateLimit(RateLimitBuckets.ModpackRead)]
        [HttpGet("/user/{userId:int}/suggestions")]
        [EndpointName("GetUserSuggestions")]
        public async Task<ActionResult<List<SuggestionDto>>> GetUserSuggestions([FromRoute] int userId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] string searchQuery = "", [FromQuery] string? filter = null)
        {
            IQueryable<Suggestion> query = context.Suggestions.Include(s => s.User).Include(s => s.Modpack).Include(s => s.Modifications).ThenInclude(m => m.Mod).Where(s => s.User.Id == userId && EF.Functions.ILike(s.User.Name, $"%{searchQuery}%"));

            if(Enum.TryParse<SuggestionState>(filter, out var suggestionState) && Enum.IsDefined(suggestionState))
            {
                query = query.Where(s => s.State == suggestionState);
            }

            PaginatedResponse<Suggestion> paginatedResponse = await paginationService.GetPaginatedData(query, page, pageSize);

            return Ok(new PaginatedResponse<SuggestionDto>()
            {
                Items = [.. paginatedResponse.Items.Select(s => new SuggestionDto(s))],
                Page = paginatedResponse.Page,
                TotalItems = paginatedResponse.TotalItems,
                TotalPages = paginatedResponse.TotalPages,
                PageSize = paginatedResponse.PageSize
            });
        }

        [RateLimit(RateLimitBuckets.ModpackWrite)]
        [Authorize(Policy = "VerifiedEmail")]
        [HttpPost]
        [EndpointName("PostSuggestion")]
        public async Task<ActionResult> PostSuggestion([FromBody] CreateSuggestionDto body, [FromRoute] int modpackId)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            int createdSuggestionId = await suggestionService.CreateSuggestionAsync(userId, body, modpackId);

            await eventDispatcher.PublishAsync<ModpackUpdatedEvent>(new(modpackId));
            
            return Ok(createdSuggestionId);
        }

        [RateLimit(RateLimitBuckets.Jobs)]
        [Authorize(Policy = "VerifiedEmail")]
        [HttpPost("{suggestionId:int}/verify")]
        [EndpointName("VerifySuggestion")]
        public async Task<ActionResult> VerifySuggestion([FromRoute] int suggestionId)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            Suggestion? currentSuggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId && s.UserId == userId);

            if (currentSuggestion is null)
            {
                return NotFound("Could not verify suggestion because it doesn't exist.");
            }

            if(currentSuggestion.State != SuggestionState.Unverified)
            {
                return BadRequest("Could not verify suggestion because it is not unverified.");
            }
            
            await suggestionService.UpdateSuggestionState(suggestionId, SuggestionState.VerificationPending);

            await redis.GetSubscriber().PublishAsync(VerificationJob.ChannelName, suggestionId);

            return NoContent();
        }

        [RateLimit(RateLimitBuckets.ModpackWrite)]
        [Authorize(Policy = "VerifiedEmail")]
        [HttpPut("{suggestionId:int}")]
        [EndpointName("UpdateSuggestion")]
        public async Task<ActionResult> UpdateSuggestion([FromRoute] int suggestionId, [FromBody] CreateSuggestionDto body)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            Suggestion? suggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId && s.UserId == userId);

            if (suggestion is null)
            {
                return NotFound("Could not update suggestion because it doesn't exist.");
            }

            await suggestionService.UpdateSuggestionAsync(body, suggestionId);

            await eventDispatcher.PublishAsync<SuggestionUpdatedEvent>(new(suggestion.ModpackId, suggestionId));

            return NoContent();
        }

        [RateLimit(RateLimitBuckets.ModpackWrite)]
        [Authorize(Policy = "VerifiedEmail")]
        [HttpDelete("{suggestionId:int}")]
        [EndpointName("DeleteSuggestion")]
        public async Task<ActionResult<SuggestionDto>> DeleteSuggestion([FromRoute] int suggestionId)
        {
            int userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            Suggestion? suggestion = await context.Suggestions.SingleOrDefaultAsync(s => s.Id == suggestionId && s.UserId == userId);

            if (suggestion is null)
            {
                return NotFound("Could not delete suggestion because it doesn't exist.");
            }

            await suggestionService.DeleteSuggestionAsync(suggestionId);

            await eventDispatcher.PublishAsync<ModpackUpdatedEvent>(new(suggestion.ModpackId));

            return NoContent();
        }
    }
}