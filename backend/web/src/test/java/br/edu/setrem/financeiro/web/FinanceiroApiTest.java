package br.edu.setrem.financeiro.web;

import io.quarkus.test.junit.QuarkusTest;
import io.restassured.http.ContentType;
import io.restassured.response.Response;
import io.smallrye.reactive.messaging.memory.InMemoryConnector;
import io.smallrye.reactive.messaging.memory.InMemorySink;
import io.smallrye.reactive.messaging.memory.InMemorySource;
import jakarta.enterprise.inject.Any;
import jakarta.inject.Inject;
import org.junit.jupiter.api.Test;

import java.util.List;
import java.util.Map;

import static io.restassured.RestAssured.given;
import static org.hamcrest.Matchers.*;
import static org.junit.jupiter.api.Assertions.*;

@QuarkusTest
class FinanceiroApiTest {

    @Inject
    @Any
    InMemoryConnector connector;

    private List<String> drenarMensagensParaConsumidor() {
        InMemorySink<String> sink = connector.sink("transacoes-out");
        InMemorySource<String> source = connector.source("transacoes-in");
        var mensagens = new java.util.ArrayList<>(sink.received());
        sink.clear();
        List<String> payloads = new java.util.ArrayList<>();
        for (var msg : mensagens) {
            payloads.add(msg.getPayload());
            source.send(msg.getPayload());
        }
        return payloads;
    }

    private void drenarFilaKafkaEAguardar(String cookie, int quantidadeEsperada) throws InterruptedException {
        drenarMensagensParaConsumidor();

        long limite = System.currentTimeMillis() + 5000;
        while (System.currentTimeMillis() < limite) {
            List<?> lista = given()
                    .cookie("access_token", cookie)
                    .when()
                    .get("/Transacao/findAll")
                    .then()
                    .statusCode(200)
                    .extract().as(List.class);
            if (lista.size() >= quantidadeEsperada) {
                return;
            }
            Thread.sleep(50);
        }
        fail("Consumidor Kafka não persistiu as " + quantidadeEsperada + " transações dentro do tempo limite.");
    }

    private void aguardarStatus(String cookie, String correlationId, String statusEsperado) throws InterruptedException {
        long limite = System.currentTimeMillis() + 5000;
        while (System.currentTimeMillis() < limite) {
            String atual = given()
                    .cookie("access_token", cookie)
                    .when()
                    .get("/Transacao/status/" + correlationId)
                    .then()
                    .statusCode(200)
                    .extract().path("status");
            if (statusEsperado.equals(atual)) {
                return;
            }
            Thread.sleep(50);
        }
        fail("Evento " + correlationId + " não atingiu o status esperado: " + statusEsperado);
    }

    @Test
    void healthCheckDisponivelEProtectedEndpointsExigemAutenticacao() {
        given().when().get("/q/health").then().statusCode(200).body("status", equalTo("UP"));
        given().when().get("/q/health/live").then().statusCode(200).body("status", equalTo("UP"));
        given().when().get("/q/health/ready").then().statusCode(200).body("status", equalTo("UP"));

        given().when().get("/Dashboard").then().statusCode(401);
        given().when().get("/Conta/findAll").then().statusCode(401);
        given().when().get("/Categoria/findAll").then().statusCode(401);
        given().when().get("/Transacao/findAll").then().statusCode(401);
        given().when().get("/auth/me").then().statusCode(401);
    }

    @Test
    void fluxoCompletoCleanArchitectureComValidacoesRegrasEKafka() throws InterruptedException {
        // 1. Registro com cookie HttpOnly
        Response regRes = given()
                .contentType(ContentType.JSON)
                .body(Map.of("nome", "Enzo Teste", "email", "enzo@setrem.edu.br", "senha", "senha123"))
                .when()
                .post("/auth/register")
                .then()
                .statusCode(201)
                .body("nome", equalTo("Enzo Teste"))
                .body("email", equalTo("enzo@setrem.edu.br"))
                .extract().response();

        String cookie = regRes.getCookie("access_token");
        assertNotNull(cookie);
        assertTrue(regRes.getHeader("Set-Cookie").contains("HttpOnly"));

        // E-mail duplicado retorna 409 com ErrorResponse JSON
        given()
                .contentType(ContentType.JSON)
                .body(Map.of("nome", "Outro", "email", "enzo@setrem.edu.br", "senha", "senha123"))
                .when()
                .post("/auth/register")
                .then()
                .statusCode(409)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()));

        // Login inválido retorna 401
        given()
                .contentType(ContentType.JSON)
                .body(Map.of("email", "enzo@setrem.edu.br", "senha", "errada"))
                .when()
                .post("/auth/login")
                .then()
                .statusCode(401)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()));

        // Login válido
        String authCookie = given()
                .contentType(ContentType.JSON)
                .body(Map.of("email", "enzo@setrem.edu.br", "senha", "senha123"))
                .when()
                .post("/auth/login")
                .then()
                .statusCode(200)
                .extract().cookie("access_token");

        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/auth/me")
                .then()
                .statusCode(200)
                .body("nome", equalTo("Enzo Teste"));

        // Rota duplicada /Conta/saldos removida (PAD-02) e erros HTTP saem em JSON (ERR-01)
        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/Conta/saldos")
                .then()
                .statusCode(405)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()));

        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/rota-inexistente")
                .then()
                .statusCode(404)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()));

        // VAL-03: saldoInicial acima de numeric(12,2) retorna 400 JSON padronizado (nunca 500)
        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of("descricao", "Estouro", "saldoInicial", 99999999999999L))
                .when()
                .post("/Conta")
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()))
                .body("errors", not(empty()));

        // VAL-03: saldoInicial negativo válido é aceito
        Number contaNegativaId = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of("descricao", "Cheque Especial", "saldoInicial", -150.50))
                .when()
                .post("/Conta")
                .then()
                .statusCode(201)
                .extract().path("id");
        given().cookie("access_token", authCookie).when().delete("/Conta/" + contaNegativaId).then().statusCode(204);

        // 2. Criar duas contas
        Number conta1Id = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of("descricao", "Nubank", "saldoInicial", 1000))
                .when()
                .post("/Conta")
                .then()
                .statusCode(201)
                .extract().path("id");

        Number conta2Id = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of("descricao", "Carteira", "saldoInicial", 200))
                .when()
                .post("/Conta")
                .then()
                .statusCode(201)
                .extract().path("id");

        // 3. Criar categoria personalizada e verificar categorias padrão
        Number catId = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of("descricao", "Mercado", "tipo", "D"))
                .when()
                .post("/Categoria")
                .then()
                .statusCode(201)
                .extract().path("id");

        List<Map<String, Object>> categorias = given()
                .cookie("access_token", authCookie)
                .when()
                .get("/Categoria/findAll")
                .then()
                .statusCode(200)
                .extract().as(List.class);
        assertTrue(categorias.size() >= 7);

        Number catSalarioId = (Number) categorias.stream()
                .filter(c -> "Salário".equals(c.get("descricao")))
                .findFirst()
                .orElseThrow()
                .get("id");

        // VAL-02 e VAL-04: valor fora de numeric(12,2) ou com 3 casas decimais é rejeitado com 400
        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Valor absurdo",
                        "valor", 99999999999L,
                        "tipo", "R",
                        "contaId", conta1Id.longValue(),
                        "categoriaId", catSalarioId.longValue()
                ))
                .when()
                .post("/Transacao")
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON)
                .body("message", not(emptyOrNullString()));

        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Tres casas",
                        "valor", 10.005,
                        "tipo", "D",
                        "contaId", conta2Id.longValue(),
                        "categoriaId", catId.longValue()
                ))
                .when()
                .post("/Transacao")
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON);

        // NEG-02: receita em categoria exclusiva de despesa é rejeitada com 400
        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Receita errada",
                        "valor", 100.00,
                        "tipo", "R",
                        "contaId", conta1Id.longValue(),
                        "categoriaId", catId.longValue()
                ))
                .when()
                .post("/Transacao")
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON);

        // VAL-01: descrição de transferência acima de 340 caracteres é rejeitada com 400
        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "contaOrigemId", conta1Id.longValue(),
                        "contaDestinoId", conta2Id.longValue(),
                        "valor", 100.00,
                        "descricao", "X".repeat(341)
                ))
                .when()
                .post("/Transacao/transferencia")
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON);

        // 4. Lançar transações assíncronas via Kafka (202 Accepted) e checar status
        String corrSalario = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Salário Mensal",
                        "valor", 3000,
                        "tipo", "R",
                        "contaId", conta1Id.longValue(),
                        "categoriaId", catSalarioId.longValue()
                ))
                .when()
                .post("/Transacao")
                .then()
                .statusCode(202)
                .body("status", equalTo("ENFILEIRADO"))
                .extract().path("correlationId");

        // Antes do consumidor rodar, status é PENDENTE
        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/Transacao/status/" + corrSalario)
                .then()
                .statusCode(200)
                .body("status", equalTo("PENDENTE"));

        String corrMercado = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Supermercado",
                        "valor", 150,
                        "tipo", "D",
                        "contaId", conta2Id.longValue(),
                        "categoriaId", catId.longValue()
                ))
                .when()
                .post("/Transacao")
                .then()
                .statusCode(202)
                .body("status", equalTo("ENFILEIRADO"))
                .extract().path("correlationId");

        List<String> payloadsLancamentos = drenarMensagensParaConsumidor();
        aguardarStatus(authCookie, corrSalario, "PROCESSADO");
        aguardarStatus(authCookie, corrMercado, "PROCESSADO");

        // 5. Filtrar e paginar transações (PERF-02)
        given()
                .cookie("access_token", authCookie)
                .queryParam("contaId", conta2Id.longValue())
                .queryParam("categoriaId", catId.longValue())
                .when()
                .get("/Transacao/findAll")
                .then()
                .statusCode(200)
                .body("size()", equalTo(1))
                .body("[0].descricao", equalTo("Supermercado"));

        given()
                .cookie("access_token", authCookie)
                .queryParam("page", 0)
                .queryParam("size", 1)
                .when()
                .get("/Transacao/findAll")
                .then()
                .statusCode(200)
                .body("size()", equalTo(1));

        // Integridade referencial ao tentar excluir conta/categoria em uso
        given().cookie("access_token", authCookie).when().delete("/Conta/" + conta1Id).then().statusCode(409);
        given().cookie("access_token", authCookie).when().delete("/Categoria/" + catId).then().statusCode(409);

        // 6. Transferência assíncrona via Kafka (202 Accepted)
        String corrTransf = given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "contaOrigemId", conta1Id.longValue(),
                        "contaDestinoId", conta2Id.longValue(),
                        "valor", 500,
                        "descricao", "Saque para carteira"
                ))
                .when()
                .post("/Transacao/transferencia")
                .then()
                .statusCode(202)
                .body("status", equalTo("ENFILEIRADO"))
                .extract().path("correlationId");

        drenarFilaKafkaEAguardar(authCookie, 4);
        aguardarStatus(authCookie, corrTransf, "PROCESSADO");

        // 7. Validar Dashboard: saldos das contas incluem transferência, mas totais gerais EXCLUEM transferência (NEG-03)
        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/Dashboard")
                .then()
                .statusCode(200)
                .body("saldoGeral", comparesEqualTo(4050.0f))
                .body("totalReceitas", comparesEqualTo(3000.0f))
                .body("totalDespesas", comparesEqualTo(150.0f))
                .body("contas.find { it.descricao == 'Nubank' }.saldoAtual", comparesEqualTo(3500.0f))
                .body("contas.find { it.descricao == 'Carteira' }.saldoAtual", comparesEqualTo(550.0f));

        // 8. NEG-01: editar uma perna da transferência é bloqueado com 400
        Number transfSaidaId = given()
                .cookie("access_token", authCookie)
                .queryParam("contaId", conta1Id.longValue())
                .queryParam("tipo", "D")
                .when()
                .get("/Transacao/findAll")
                .then()
                .statusCode(200)
                .extract().path("[0].id");

        given()
                .cookie("access_token", authCookie)
                .contentType(ContentType.JSON)
                .body(Map.of(
                        "descricao", "Quebrar par",
                        "valor", 999,
                        "tipo", "R",
                        "contaId", conta1Id.longValue(),
                        "categoriaId", catSalarioId.longValue()
                ))
                .when()
                .put("/Transacao/" + transfSaidaId)
                .then()
                .statusCode(400)
                .contentType(ContentType.JSON);

        // 9. Isolamento entre usuários
        String outroCookie = given()
                .contentType(ContentType.JSON)
                .body(Map.of("nome", "Outro Usuário", "email", "outro@setrem.edu.br", "senha", "senha123"))
                .when()
                .post("/auth/register")
                .then()
                .statusCode(201)
                .extract().cookie("access_token");

        given()
                .cookie("access_token", outroCookie)
                .when()
                .get("/Conta/findAll")
                .then()
                .statusCode(200)
                .body("size()", equalTo(0));

        // Outro usuário não vê status de evento que não lhe pertence
        given()
                .cookie("access_token", outroCookie)
                .when()
                .get("/Transacao/status/" + corrSalario)
                .then()
                .statusCode(200)
                .body("status", equalTo("PENDENTE"));

        // 10. Excluir uma perna da transferência remove as duas pernas
        given()
                .cookie("access_token", authCookie)
                .when()
                .delete("/Transacao/" + transfSaidaId)
                .then()
                .statusCode(204);

        given()
                .cookie("access_token", authCookie)
                .when()
                .get("/Dashboard")
                .then()
                .statusCode(200)
                .body("contas.find { it.descricao == 'Nubank' }.saldoAtual", comparesEqualTo(4000.0f))
                .body("contas.find { it.descricao == 'Carteira' }.saldoAtual", comparesEqualTo(50.0f));

        // 11. KAF-04: excluir transação e reenviar evento Kafka antigo não recria a transação
        Number mercadoId = given()
                .cookie("access_token", authCookie)
                .queryParam("busca", "Supermercado")
                .when()
                .get("/Transacao/findAll")
                .then()
                .statusCode(200)
                .extract().path("[0].id");

        given().cookie("access_token", authCookie).when().delete("/Transacao/" + mercadoId).then().statusCode(204);

        InMemorySource<String> source = connector.source("transacoes-in");
        for (String payload : payloadsLancamentos) {
            source.send(payload);
        }
        Thread.sleep(250);

        given()
                .cookie("access_token", authCookie)
                .queryParam("busca", "Supermercado")
                .when()
                .get("/Transacao/findAll")
                .then()
                .statusCode(200)
                .body("size()", equalTo(0));

        // 12. KAF-01: erro permanente no consumidor registra status ERRO consultável via API
        String corrErro = "corr-erro-permanente";
        String eventoInvalidoJson = """
                {"correlationId":"corr-erro-permanente","operacao":"LANCAMENTO","usuarioId":1,"descricao":"Teste","valor":10.00,"tipo":"D","datatransacao":"2026-12-02T12:00:00","contaId":99999,"categoriaId":99999}
                """;
        source.send(eventoInvalidoJson);
        aguardarStatus(authCookie, corrErro, "ERRO");

        // 13. Logout
        Response logoutRes = given()
                .cookie("access_token", authCookie)
                .when()
                .post("/auth/logout")
                .then()
                .statusCode(204)
                .extract().response();

        assertTrue(logoutRes.getHeader("Set-Cookie").contains("Max-Age=0"));
    }
}
