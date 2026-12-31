using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Models.GymbertDB;

[PrimaryKey("Owner", "Workout")]
public partial class Job
{
    [Key]
    [StringLength(64)]
    [Unicode(false)]
    public string Owner { get; set; } = null!;

    [Key]
    [StringLength(64)]
    [Unicode(false)]
    public string Workout { get; set; } = null!;

    public long? Due { get; set; }

    public int Attempts { get; set; }

    public Guid Revision { get; set; }

    [ForeignKey("Owner")]
    [InverseProperty("Jobs")]
    public virtual User OwnerNavigation { get; set; } = null!;
}
