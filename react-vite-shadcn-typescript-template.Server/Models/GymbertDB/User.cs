using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Models.GymbertDB;

public partial class User
{
    [Key]
    [StringLength(64)]
    [Unicode(false)]
    public string Id { get; set; } = null!;

    [StringLength(32)]
    [Unicode(false)]
    public string Generation { get; set; } = null!;

    [StringLength(64)]
    [Unicode(false)]
    public string? Telegram { get; set; }

    [StringLength(64)]
    [Unicode(false)]
    public string? Link { get; set; }

    [Unicode(false)]
    public string Data { get; set; } = null!;

    [InverseProperty("OwnerNavigation")]
    public virtual ICollection<ChatMessage> ChatMessages { get; set; } = new List<ChatMessage>();

    [InverseProperty("OwnerNavigation")]
    public virtual ICollection<Job> Jobs { get; set; } = new List<Job>();
}
