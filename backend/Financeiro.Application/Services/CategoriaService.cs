using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;

namespace Financeiro.Application.Services;

public class CategoriaService : ICategoriaService
{
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly IRepositoryBase<Transacao> _transacaoRepository;

    public CategoriaService(IRepositoryBase<Categoria> categoriaRepository, IRepositoryBase<Transacao> transacaoRepository)
    {
        _categoriaRepository = categoriaRepository;
        _transacaoRepository = transacaoRepository;
    }

    public IReadOnlyList<CategoriaDTO> Listar(AuthData auth)
        => _categoriaRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .OrderBy(x => x.Id)
            .AsEnumerable()
            .Select(ParaDto)
            .ToList();

    public CategoriaDTO Criar(AuthData auth, CategoriaRequest request)
    {
        var categoria = new Categoria
        {
            Descricao = request.Descricao.Trim(),
            Tipo = ResolverTipo(request.Tipo),
            UsuarioId = auth.IdUsuario
        };

        _categoriaRepository.Insert(categoria);
        return ParaDto(categoria);
    }

    public CategoriaDTO Atualizar(AuthData auth, int categoriaId, CategoriaRequest request)
    {
        var categoria = BuscarDoUsuario(auth, categoriaId);

        categoria.Descricao = request.Descricao.Trim();
        if (!string.IsNullOrWhiteSpace(request.Tipo))
        {
            categoria.Tipo = ResolverTipo(request.Tipo);
        }

        _categoriaRepository.Update(categoria);
        return ParaDto(categoria);
    }

    public void Excluir(AuthData auth, int categoriaId)
    {
        var categoria = BuscarDoUsuario(auth, categoriaId);

        if (_transacaoRepository.Query(x => x.CategoriaId == categoriaId && x.UsuarioId == auth.IdUsuario).Any())
        {
            throw new ConflitoException("Não é possível excluir uma categoria que possui transações vinculadas.");
        }

        _categoriaRepository.Remove(categoria);
    }

    // Categoria de outro usuário responde "não encontrada" (não revela que o id existe).
    private Categoria BuscarDoUsuario(AuthData auth, int categoriaId)
    {
        var categoria = _categoriaRepository.FindById(categoriaId);
        if (categoria is null || categoria.UsuarioId != auth.IdUsuario)
        {
            throw new RecursoNaoEncontradoException("Categoria não encontrada.");
        }

        return categoria;
    }

    private static TipoCategoria ResolverTipo(string? codigo)
        => CodigosTipo.Categoria(codigo) ?? throw new RegraNegocioException("Tipo de categoria inválido.");

    private static CategoriaDTO ParaDto(Categoria categoria)
        => new(categoria.Id, categoria.Descricao, categoria.Tipo.ToString());
}
