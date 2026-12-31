using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Models.GymbertDB;

[Index("Owner", "Sequence", Name = "IX_ChatMessages_Owner_Sequence", IsUnique = true)]
public partial class ChatMessage
{
    [Key]
    public Guid Id { get; set; }

    [StringLength(64)]
    [Unicode(false)]
    public string Owner { get; set; } = null!;

    public long Sequence { get; set; }

    [Unicode(false)]
    public string Data { get; set; } = null!;

    [ForeignKey("Owner")]
    [InverseProperty("ChatMessages")]
    public virtual User OwnerNavigation { get; set; } = null!;
}
