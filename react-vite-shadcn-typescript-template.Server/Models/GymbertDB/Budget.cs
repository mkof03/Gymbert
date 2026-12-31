using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Gymbert.Models.GymbertDB;

[Table("Budget")]
public partial class Budget
{
    [Key]
    [StringLength(7)]
    [Unicode(false)]
    public string Month { get; set; } = null!;

    public int Calls { get; set; }
}
