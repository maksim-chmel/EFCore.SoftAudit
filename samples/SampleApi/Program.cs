using EFCore.SoftAudit;
using Microsoft.EntityFrameworkCore;
using SampleApi;
using SampleApi.Data;
using SampleApi.DTO;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSoftAudit<AppDbContext>(options =>
    options.UseSqlite("Data Source=sample.db"));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapPost("/orders", async (AppDbContext db, CreateOrderRequest request) =>
{
    var order = new Order
    {
        Name = request.Name,
        Quantity = request.Quantity
    };
    db.Orders.Add(order);
    await db.SaveChangesAsync();
    return Results.Created($"/orders/{order.Id}",order);
    
});
app.MapGet("/orders", async (AppDbContext db) =>
{
   var listOrders = await db.Orders.ToListAsync();
   return Results.Ok(listOrders);
    
});
app.MapDelete("/orders/{id}", async (AppDbContext db , int id) =>
{
  var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id);
  if (order == null) return Results.NotFound();
  db.Orders.Remove(order);
  await db.SaveChangesAsync();
  return Results.NoContent();
  
    
});
app.MapGet("/orders/deleted", async (AppDbContext db) =>
    Results.Ok(await db.Orders.OnlyDeleted().ToListAsync()));
app.MapPost("/orders/{id}/restore", async (AppDbContext db, int id) =>
{
    var order = await db.Orders.OnlyDeleted().FirstOrDefaultAsync(o => o.Id == id);
    if (order == null) return Results.NotFound();
    db.Restore(order);
    await db.SaveChangesAsync();
    return Results.Ok(order);
});
app.Run();