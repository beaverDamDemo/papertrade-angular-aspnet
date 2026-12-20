namespace PaperTrade.Api.Dto
{
    /// <summary>Returned by register and login. Role is also inside the token; it is here for convenience.</summary>
    public record AuthResponseDto(string Token, string Username, string Role);
}
