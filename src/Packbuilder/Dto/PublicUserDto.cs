using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Packbuilder.Models;
using Packbuilder.Models.enums;

namespace Packbuilder.Dto
{
    // A user as seen by anyone. Never add private fields such as email here.
    public class PublicUserDto
    {
        [JsonPropertyName("id")]
        public required int Id { get; set; }
        [JsonPropertyName("name")]
        public required string Name { get; set; }
        [JsonPropertyName("imageType")]
        public required ImageType ImageType { get; set; }
        [JsonPropertyName("imageValue")]
        public required string ImageValue { get; set; }

        [SetsRequiredMembers]
        public PublicUserDto(User user)
        {
            Id = user.Id;
            Name = user.Name;
            ImageType = user.ImageType;
            ImageValue = user.ImageValue;
        }
    }
}
