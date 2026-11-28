using System.ComponentModel.DataAnnotations;
using CLBVo.Helpers;

namespace CLBVo.Models;

public class ProgressNote
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public Member? Member { get; set; }

    public string CoachId { get; set; } = ""; 
    public string CoachName { get; set; } = "";

    public DateTime Date { get; set; } = TimeHelper.NowVN();

    [MaxLength(1000)]
    public string Note { get; set; } = "";
}