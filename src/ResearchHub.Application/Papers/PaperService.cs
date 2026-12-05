using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ResearchHub.Application.Common;
using ResearchHub.Domain.Entities;
using FluentValidation;
namespace ResearchHub.Application.Papers
{
    public class PaperService
    {
        private readonly IPaperRepository _paperRepository;
        private readonly IProjectRepository _projectRepository;
        private readonly ITagRepository _tagRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IValidator<CreatePaperRequest> _createValidator;
        private readonly IValidator<UpdatePaperRequest> _updateValidator;
        private readonly IValidator<AddTagRequest> _addTagValidator;
        private readonly IUserRepository _userRepository;
        private const int MaxSearchTerms = 5;
        private const int MaxSearchResults = 50;
        private readonly IValidator<PaperSearchRequest> _searchValidator;   
        public PaperService(
            IPaperRepository paperRepository,
            IProjectRepository projectRepository,
            ITagRepository tagRepository,
            IUnitOfWork unitOfWork,
            IValidator<CreatePaperRequest> createValidator,
            IValidator<UpdatePaperRequest> updateValidator,
            IValidator<AddTagRequest> addTagValidator,
            IUserRepository userRepository,
            IValidator<PaperSearchRequest> searchValidator)
        {
            _paperRepository = paperRepository;
            _projectRepository = projectRepository;
            _tagRepository = tagRepository;
            _unitOfWork = unitOfWork;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _addTagValidator = addTagValidator;
            _userRepository = userRepository;
            _searchValidator = searchValidator;
        }
        public async Task<PaperDto> CreateAsync(Guid projectId, CreatePaperRequest request, Guid currentUserId)
        {
            await _createValidator.ValidateOrThrowAsync(request);
            await EnsureIsProjectMemberAsync(projectId, currentUserId);

            var paper = new ResearchPaper(
                projectId,
                request.Title,
                request.Authors,
                request.Abstract,
                request.PublicationDate,
                request.DoiOrUrl,
                request.PdfReference,
                currentUserId);

            if (request.Tags is not null)
            {
                foreach (var tagName in request.Tags)
                {
                    var tag = await GetOrCreateTagAsync(projectId, tagName);
                    paper.AddTag(tag);
                }
            }

            await _paperRepository.AddAsync(paper);
            await _unitOfWork.SaveChangesAsync();

            return await ToDtoAsync(paper);
        }
        public async Task<IReadOnlyList<PaperDto>> GetByProjectIdAsync(Guid projectId, PaperFilter? filter, Guid currentUserId)
        {
            await EnsureIsProjectMemberAsync(projectId, currentUserId);

            var papers = await _paperRepository.GetByProjectIdAsync(projectId, filter);
            var names = await UserNames.LoadAsync(_userRepository, papers.Select(p => p.AddedByUserId));
            return papers.Select(p => ToDto(p, names)).ToList();
        }
        public async Task<PaperDto> GetByIdAsync(Guid paperId, Guid currentUserId)
        {
            var paper = await GetPaperOrThrow(paperId);
            await EnsureIsProjectMemberAsync(paper.ProjectId, currentUserId);

            return await ToDtoAsync(paper);
        }
        public async Task<PaperDto> UpdateAsync(Guid paperId, UpdatePaperRequest request, Guid currentUserId)
        {
            await _updateValidator.ValidateOrThrowAsync(request);
            var paper = await GetPaperOrThrow(paperId);
            await EnsureIsProjectMemberAsync(paper.ProjectId, currentUserId);

            paper.UpdateDetails(
                request.Title,
                request.Authors,
                request.Abstract,
                request.PublicationDate,
                request.DoiOrUrl,
                request.PdfReference);

            await _unitOfWork.SaveChangesAsync();

            return await ToDtoAsync(paper);
        }
        public async Task DeleteAsync(Guid paperId, Guid currentUserId)
        {
            var paper = await GetPaperOrThrow(paperId);
            await EnsureIsProjectMemberAsync(paper.ProjectId, currentUserId);

            _paperRepository.Remove(paper);
            await _unitOfWork.SaveChangesAsync();
        }
        public async Task<PaperDto> AddTagAsync(Guid paperId, AddTagRequest request, Guid currentUserId)
        {
            await _addTagValidator.ValidateOrThrowAsync(request);
            var paper = await GetPaperOrThrow(paperId);
            await EnsureIsProjectMemberAsync(paper.ProjectId, currentUserId);

            var tag = await GetOrCreateTagAsync(paper.ProjectId, request.Name);
            paper.AddTag(tag);

            await _unitOfWork.SaveChangesAsync();

            return await ToDtoAsync(paper);
        }

        public async Task<PaperDto> RemoveTagAsync(Guid paperId, Guid tagId, Guid currentUserId)
        {
            var paper = await GetPaperOrThrow(paperId);
            await EnsureIsProjectMemberAsync(paper.ProjectId, currentUserId);

            paper.RemoveTag(tagId);
            await _unitOfWork.SaveChangesAsync();

            return await ToDtoAsync(paper);
        }

        private async Task<Tag> GetOrCreateTagAsync(Guid projectId, string tagName)
        {
            var existing = await _tagRepository.GetByProjectIdAndNameAsync(projectId, tagName);
            if (existing is not null)
                return existing;

            var tag = new Tag(projectId, tagName);
            await _tagRepository.AddAsync(tag);
            return tag;
        }

        private async Task<ResearchPaper> GetPaperOrThrow(Guid paperId) =>
            await _paperRepository.GetByIdAsync(paperId)
                ?? throw new KeyNotFoundException("Paper not found.");

        private async Task EnsureIsProjectMemberAsync(Guid projectId, Guid userId)
        {
            var project = await _projectRepository.GetByIdAsync(projectId)
                ?? throw new KeyNotFoundException("Project not found.");

            if (!project.Members.Any(m => m.UserId == userId))
                throw new Common.ForbiddenAccessException("You are not a member of this project.");
        }

        private async Task<PaperDto> ToDtoAsync(ResearchPaper paper)
        {
            var names = await UserNames.LoadAsync(_userRepository, new[] { paper.AddedByUserId });
            return ToDto(paper, names);
        }
        public async Task<PaperSearchResult> SearchAsync(PaperSearchRequest request, Guid currentUserId)
        {
            await _searchValidator.ValidateOrThrowAsync(request);

            var terms = request.Query
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Take(MaxSearchTerms)
                .ToList();

            var page = await _paperRepository.SearchAsync(currentUserId, terms, request.ProjectId, MaxSearchResults);
            var names = await UserNames.LoadAsync(_userRepository, page.Items.Select(p => p.AddedByUserId));

            return new PaperSearchResult(
                page.Items.Select(p => ToDto(p, names)).ToList(),
                page.Total,
                MaxSearchResults);
        }

        private static PaperDto ToDto(ResearchPaper paper, UserNames names) => new(
            paper.Id,
            paper.ProjectId,
            paper.Title,
            paper.Authors,
            paper.Abstract,
            paper.PublicationDate,
            paper.DoiOrUrl,
            paper.PdfReference,
            paper.AddedByUserId,
            names.Of(paper.AddedByUserId),
            paper.CreatedAt,
            paper.Tags
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .Select(t => new TagDto(t.Id, t.Name))
            .ToList());
    }
}
    
