using System.Globalization;
using Financeiro.Domain.DTO;
using Financeiro.Domain.DTO.Auth;
using Financeiro.Domain.DTO.Eventos;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Exceptions;
using Financeiro.Domain.Interfaces.Application;
using Financeiro.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Application.Services;

// Transações: filtros, edição/exclusão e lançamentos/transferências assíncronos. Lançar e transferir só
// validam e publicam o evento (resposta 202); o consumidor Kafka grava chamando ProcessarEvento.
public class TransacaoService : ITransacaoService
{
    private const string StatusEnfileirado = "ENFILEIRADO";

    private readonly IRepositoryBase<Transacao> _transacaoRepository;
    private readonly IRepositoryBase<Conta> _contaRepository;
    private readonly IRepositoryBase<Categoria> _categoriaRepository;
    private readonly ITransacaoEventPublisher _eventPublisher;
    private readonly IUnitOfWork _unitOfWork;

    public TransacaoService(
        IRepositoryBase<Transacao> transacaoRepository,
        IRepositoryBase<Conta> contaRepository,
        IRepositoryBase<Categoria> categoriaRepository,
        ITransacaoEventPublisher eventPublisher,
        IUnitOfWork unitOfWork)
    {
        _transacaoRepository = transacaoRepository;
        _contaRepository = contaRepository;
        _categoriaRepository = categoriaRepository;
        _eventPublisher = eventPublisher;
        _unitOfWork = unitOfWork;
    }

    public IReadOnlyList<TransacaoResponseDTO> ListarFiltradas(AuthData auth, TransacaoFiltro filtro)
    {
        var inicio = LerLimiteData(filtro.DataInicio, inicioDoDia: true);
        var fim = LerLimiteData(filtro.DataFim, inicioDoDia: false);

        var consulta = _transacaoRepository
            .Query(x => x.UsuarioId == auth.IdUsuario)
            .Include(x => x.Conta)
            .Include(x => x.Categoria)
            .AsQueryable();

        if (filtro.ContaId is not null)
        {
            consulta = consulta.Where(x => x.ContaId == filtro.ContaId);
        }

        if (filtro.CategoriaId is not null)
        {
            consulta = consulta.Where(x => x.CategoriaId == filtro.CategoriaId);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Tipo))
        {
            // Tipo desconhecido não casa com nada (mesmo resultado da versão Java: lista vazia).
            var tipo = CodigosTipo.Transacao(filtro.Tipo);
            consulta = tipo is null ? consulta.Where(_ => false) : consulta.Where(x => x.Tipo == tipo);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Busca))
        {
            // Busca parametrizada (o EF escapa os curingas do LIKE).
            var busca = filtro.Busca.Trim().ToLower();
            consulta = consulta.Where(x => x.Descricao.ToLower().Contains(busca));
        }

        if (inicio is not null)
        {
            consulta = consulta.Where(x => x.Datatransacao >= inicio);
        }

        if (fim is not null)
        {
            consulta = consulta.Where(x => x.Datatransacao <= fim);
        }

        return consulta
            .OrderByDescending(x => x.Datatransacao)
            .ThenByDescending(x => x.Id)
            .AsEnumerable()
            .Select(TransacaoResponseDTO.De)
            .ToList();
    }

    public EventoEnfileiradoDTO SolicitarLancamento(AuthData auth, TransacaoRequest request)
    {
        var tipo = CodigosTipo.Transacao(request.Tipo)
                   ?? throw new RegraNegocioException("Tipo de transação inválido. Use 'R' ou 'D'.");

        if (!ContaDoUsuario(auth, request.ContaId))
        {
            throw new RegraNegocioException("Conta não encontrada para o usuário.");
        }

        if (!CategoriaDoUsuario(auth, request.CategoriaId))
        {
            throw new RegraNegocioException("Categoria não encontrada para o usuário.");
        }

        var correlationId = Guid.NewGuid().ToString();
        _eventPublisher.Publicar(new TransacaoEvento(
            correlationId,
            TransacaoEvento.OperacaoLancamento,
            auth.IdUsuario,
            request.Descricao.Trim(),
            request.Valor!.Value,
            tipo.ToString(),
            DataSemFuso(request.Datatransacao ?? DateTime.Now),
            request.ContaId,
            request.CategoriaId,
            ContaOrigemId: null,
            ContaDestinoId: null,
            TransferenciaId: null));

        return new EventoEnfileiradoDTO(StatusEnfileirado, correlationId, "Transação enfileirada no Kafka para gravação assíncrona.");
    }

    public EventoEnfileiradoDTO SolicitarTransferencia(AuthData auth, TransferenciaDTO request)
    {
        if (request.ContaOrigemId == request.ContaDestinoId)
        {
            throw new RegraNegocioException("Conta de origem e conta de destino devem ser diferentes.");
        }

        if (!ContaDoUsuario(auth, request.ContaOrigemId))
        {
            throw new RegraNegocioException("Conta de origem não encontrada.");
        }

        if (!ContaDoUsuario(auth, request.ContaDestinoId))
        {
            throw new RegraNegocioException("Conta de destino não encontrada.");
        }

        if (request.CategoriaId is not null && !CategoriaDoUsuario(auth, request.CategoriaId))
        {
            throw new RegraNegocioException("Categoria informada não encontrada.");
        }

        var correlationId = Guid.NewGuid().ToString();
        var descricao = string.IsNullOrWhiteSpace(request.Descricao) ? "Transferência entre contas" : request.Descricao.Trim();

        _eventPublisher.Publicar(new TransacaoEvento(
            correlationId,
            TransacaoEvento.OperacaoTransferencia,
            auth.IdUsuario,
            descricao,
            request.Valor!.Value,
            Tipo: null,
            DataSemFuso(request.Datatransacao ?? DateTime.Now),
            ContaId: null,
            request.CategoriaId,
            request.ContaOrigemId,
            request.ContaDestinoId,
            Guid.NewGuid().ToString()));

        return new EventoEnfileiradoDTO(StatusEnfileirado, correlationId, "Transferência enfileirada no Kafka para gravação assíncrona.");
    }

    public TransacaoResponseDTO Atualizar(AuthData auth, int transacaoId, TransacaoRequest request)
    {
        var transacao = _transacaoRepository.FindById(transacaoId);
        if (transacao is null || transacao.UsuarioId != auth.IdUsuario)
        {
            throw new RecursoNaoEncontradoException("Transação não encontrada.");
        }

        if (!ContaDoUsuario(auth, request.ContaId))
        {
            throw new RegraNegocioException("Conta inválida.");
        }

        if (!CategoriaDoUsuario(auth, request.CategoriaId))
        {
            throw new RegraNegocioException("Categoria inválida.");
        }

        var tipo = CodigosTipo.Transacao(request.Tipo) ?? throw new RegraNegocioException("Tipo inválido.");

        transacao.Descricao = request.Descricao.Trim();
        transacao.Valor = request.Valor!.Value;
        transacao.Tipo = tipo;
        if (request.Datatransacao is not null)
        {
            transacao.Datatransacao = DataSemFuso(request.Datatransacao.Value);
        }
        transacao.ContaId = request.ContaId!.Value;
        transacao.CategoriaId = request.CategoriaId!.Value;

        _transacaoRepository.Update(transacao);

        var atualizada = _transacaoRepository
            .Query(x => x.Id == transacaoId)
            .Include(x => x.Conta)
            .Include(x => x.Categoria)
            .First();

        return TransacaoResponseDTO.De(atualizada);
    }

    // Excluir uma perna de transferência remove as duas (excluirPar = true, padrão da API).
    public void Excluir(AuthData auth, int transacaoId, bool excluirPar)
    {
        var transacao = _transacaoRepository.FindById(transacaoId);
        if (transacao is null || transacao.UsuarioId != auth.IdUsuario)
        {
            throw new RecursoNaoEncontradoException("Transação não encontrada.");
        }

        if (excluirPar && transacao.TransferenciaId is not null)
        {
            // A outra perna vem do Query (sem rastreamento) e é removida pela chave; a perna já carregada entra como está.
            var pernas = _transacaoRepository
                .Query(x => x.TransferenciaId == transacao.TransferenciaId && x.UsuarioId == auth.IdUsuario && x.Id != transacao.Id)
                .ToList();
            pernas.Add(transacao);

            _transacaoRepository.RemoveRange(pernas);
            return;
        }

        _transacaoRepository.Remove(transacao);
    }

    public void ProcessarEvento(TransacaoEvento evento)
    {
        if (evento is null || string.IsNullOrWhiteSpace(evento.CorrelationId))
        {
            return;
        }

        _unitOfWork.ExecuteInTransaction(() =>
        {
            // Idempotência: o mesmo evento entregue de novo pelo Kafka não grava duas vezes.
            if (_transacaoRepository.Query(x => x.CorrelationId == evento.CorrelationId).Any())
            {
                return;
            }

            if (evento.Operacao == TransacaoEvento.OperacaoLancamento)
            {
                _transacaoRepository.Insert(new Transacao
                {
                    Descricao = evento.Descricao,
                    Valor = evento.Valor,
                    Tipo = CodigosTipo.Transacao(evento.Tipo) ?? throw new RegraNegocioException("Tipo de transação inválido no evento."),
                    Datatransacao = DataSemFuso(evento.Datatransacao),
                    ContaId = evento.ContaId ?? throw new RegraNegocioException("Conta ausente no evento."),
                    CategoriaId = evento.CategoriaId ?? throw new RegraNegocioException("Categoria ausente no evento."),
                    UsuarioId = evento.UsuarioId,
                    CorrelationId = evento.CorrelationId
                });
                return;
            }

            if (evento.Operacao == TransacaoEvento.OperacaoTransferencia)
            {
                var origem = ContaDoEvento(evento.ContaOrigemId, evento.UsuarioId, "Conta de origem não encontrada no processamento.");
                var destino = ContaDoEvento(evento.ContaDestinoId, evento.UsuarioId, "Conta de destino não encontrada no processamento.");
                var categoriaId = ResolverCategoriaTransferencia(evento.CategoriaId, evento.UsuarioId);

                _transacaoRepository.InsertRange(
                [
                    new Transacao
                    {
                        Descricao = $"{evento.Descricao} (para {destino.Descricao})",
                        Valor = evento.Valor,
                        Tipo = TipoTransacao.D,
                        Datatransacao = DataSemFuso(evento.Datatransacao),
                        TransferenciaId = evento.TransferenciaId,
                        ContaId = origem.Id,
                        CategoriaId = categoriaId,
                        UsuarioId = evento.UsuarioId,
                        CorrelationId = evento.CorrelationId
                    },
                    new Transacao
                    {
                        Descricao = $"{evento.Descricao} (de {origem.Descricao})",
                        Valor = evento.Valor,
                        Tipo = TipoTransacao.R,
                        Datatransacao = DataSemFuso(evento.Datatransacao),
                        TransferenciaId = evento.TransferenciaId,
                        ContaId = destino.Id,
                        CategoriaId = categoriaId,
                        UsuarioId = evento.UsuarioId,
                        CorrelationId = evento.CorrelationId
                    }
                ]);
            }
        });
    }

    private bool ContaDoUsuario(AuthData auth, int? contaId)
        => contaId is not null && _contaRepository.Query(x => x.Id == contaId && x.UsuarioId == auth.IdUsuario).Any();

    private bool CategoriaDoUsuario(AuthData auth, int? categoriaId)
        => categoriaId is not null && _categoriaRepository.Query(x => x.Id == categoriaId && x.UsuarioId == auth.IdUsuario).Any();

    private Conta ContaDoEvento(int? contaId, int usuarioId, string mensagem)
        => _contaRepository.Query(x => x.Id == contaId && x.UsuarioId == usuarioId).FirstOrDefault()
           ?? throw new RecursoNaoEncontradoException(mensagem);

    // Categoria informada (do usuário) ou a categoria "Transferência..." do usuário; cria se não existir.
    private int ResolverCategoriaTransferencia(int? categoriaId, int usuarioId)
    {
        if (categoriaId is not null)
        {
            return _categoriaRepository.Query(x => x.Id == categoriaId && x.UsuarioId == usuarioId).Select(x => (int?)x.Id).FirstOrDefault()
                   ?? throw new RegraNegocioException("Categoria informada não encontrada.");
        }

        var existente = _categoriaRepository
            .Query(x => x.UsuarioId == usuarioId && x.Descricao.ToLower().StartsWith("transfer"))
            .OrderBy(x => x.Id)
            .Select(x => (int?)x.Id)
            .FirstOrDefault();

        if (existente is not null)
        {
            return existente.Value;
        }

        var nova = new Categoria { Descricao = "Transferência", Tipo = TipoCategoria.A, UsuarioId = usuarioId };
        _categoriaRepository.Insert(nova);
        return nova.Id;
    }

    // A coluna datatransacao é "timestamp without time zone" (hora local, como o LocalDateTime da versão Java).
    // Data recebida com fuso (ex.: "...Z" ou "-03:00") é convertida para a hora local do servidor; sem fuso, fica como veio.
    public static DateTime DataSemFuso(DateTime data)
        => data.Kind switch
        {
            DateTimeKind.Utc => DateTime.SpecifyKind(data.ToLocalTime(), DateTimeKind.Unspecified),
            DateTimeKind.Local => DateTime.SpecifyKind(data, DateTimeKind.Unspecified),
            _ => data
        };

    // "yyyy-MM-dd" = dia inteiro (início 00:00 / fim 23:59:59.9999999); senão data/hora ISO.
    private static DateTime? LerLimiteData(string? valor, bool inicioDoDia)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var texto = valor.Trim();
        if (texto.Length == 10 && DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
        {
            return inicioDoDia ? data : data.AddDays(1).AddTicks(-1);
        }

        if (DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataHora))
        {
            return dataHora;
        }

        throw new RegraNegocioException("Formato de data inválido. Use yyyy-MM-dd.");
    }
}
