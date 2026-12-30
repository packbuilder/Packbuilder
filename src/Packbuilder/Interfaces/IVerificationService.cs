using Packbuilder.Dto.Create;
using Packbuilder.Dto.ModpackDtos;
using Packbuilder.Dto.ServiceDtos;
using Packbuilder.Models;
using Packbuilder.Models.enums;

namespace Packbuilder.Interfaces
{
    public interface IVerificationService
    {
        public Task<int> VerifyMinecraftSuggestionAsync(int suggestionId);
    } 
}