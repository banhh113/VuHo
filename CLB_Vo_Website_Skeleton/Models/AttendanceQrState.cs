using System.ComponentModel.DataAnnotations;

namespace CLBVo.Models;

public sealed class AttendanceQrState
{
    [MaxLength(32)]
    public string Id { get; set; } = "active";

    [MaxLength(64)]
    public string Nonce { get; set; } = "";
}
