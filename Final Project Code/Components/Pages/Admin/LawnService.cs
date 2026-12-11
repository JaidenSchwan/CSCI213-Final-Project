using Microsoft.EntityFrameworkCore;

namespace Final_Project.Data;

// GLC-7: a lawn care service the business offers, with its price.
public sealed class LawnService
{
    public int Id { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string Name { get; set; } = "";

    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string Description { get; set; } = "";

    [Precision(10, 2)]
    public decimal Price { get; set; }

    // Turning a service off hides it from customers without deleting old records.
    public bool IsActive { get; set; } = true;

    // Starting services every teammate's database gets on db-update.
    // Prices are placeholders until the team agrees on real ones.
    public static readonly LawnService[] StartingServices =
    [
        new() { Id = 1, Name = "Lawn Mowing", Description = "Mowing of the full lawn, with clippings cleaned off walkways.", Price = 45m },
        new() { Id = 2, Name = "Weed Control", Description = "Treatment of weeds across the lawn and garden edges.", Price = 65m },
        new() { Id = 3, Name = "Fertilization", Description = "Fertilizer application to keep the lawn healthy and green.", Price = 60m },
        new() { Id = 4, Name = "Snow Removal (seasonal)", Description = "Clearing snow from driveways and walkways during winter.", Price = 75m },
        new() { Id = 5, Name = "Leaf Removal (seasonal)", Description = "Raking and hauling away fallen leaves in the fall.", Price = 80m },
        new() { Id = 6, Name = "Lawn Aeration", Description = "Core aeration to loosen soil and help roots grow.", Price = 90m },
        new() { Id = 7, Name = "Lawn Trimming and Edging", Description = "Trimming around obstacles and edging along sidewalks and beds.", Price = 40m },
    ];
}