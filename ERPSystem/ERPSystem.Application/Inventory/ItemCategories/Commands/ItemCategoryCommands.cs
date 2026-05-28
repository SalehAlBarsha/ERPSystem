using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.ItemCategories.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.ItemCategories.Commands;

public class CreateItemCategoryCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentCategoryId { get; set; }
}

public class CreateItemCategoryCommandHandler : IRequestHandler<CreateItemCategoryCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateItemCategoryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateItemCategoryCommand request, CancellationToken cancellationToken)
    {
        if (await _context.ItemCategories.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception("كود التصنيف موجود مسبقاً.");

        var entity = new ItemCategory
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            ParentCategoryId = request.ParentCategoryId,
            CreatedAt = DateTime.UtcNow
        };

        _context.ItemCategories.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdateItemCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentCategoryId { get; set; }
    public bool IsActive { get; set; }
}

public class UpdateItemCategoryCommandHandler : IRequestHandler<UpdateItemCategoryCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateItemCategoryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateItemCategoryCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.ItemCategories.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("التصنيف غير موجود.");

        if (request.ParentCategoryId == request.Id)
            throw new Exception("لا يمكن جعل التصنيف أباً لنفسه.");

        if (await _context.ItemCategories.AnyAsync(c => c.Code == request.Code && c.Id != request.Id, cancellationToken))
            throw new Exception("كود التصنيف موجود مسبقاً.");

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.ParentCategoryId = request.ParentCategoryId;
        entity.IsActive = request.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteItemCategoryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteItemCategoryCommandHandler : IRequestHandler<DeleteItemCategoryCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteItemCategoryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteItemCategoryCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.ItemCategories.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("التصنيف غير موجود.");

        if (await _context.ItemCategories.AnyAsync(c => c.ParentCategoryId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف تصنيف يحتوي على تصنيفات فرعية.");

        if (await _context.Items.AnyAsync(i => i.CategoryId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف تصنيف مرتبط بأصناف.");

        _context.ItemCategories.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
