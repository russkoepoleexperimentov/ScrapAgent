package com.screpa.api;

import com.fasterxml.jackson.databind.ObjectMapper;
import com.sun.net.httpserver.HttpServer;
import org.junit.jupiter.api.Test;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.atomic.AtomicReference;
import static org.junit.jupiter.api.Assertions.*;

class ProtocolTest {
    private final ObjectMapper json = new ObjectMapper();
    private InputStream bytes(String value) {
        return new ByteArrayInputStream(value.getBytes(StandardCharsets.UTF_8));
    }

    @Test void parsesUtf8MultilineCrLfCommentsAndStopsAtTerminalEvent() throws Exception {
        String wire = "\uFEFF: heartbeat\r\nevent: message.delta\r\ndata: {\r\ndata: \"text\":\"Привет\"}\r\n\r\n"
                + "event: turn.completed\r\ndata: {\"conversationId\":\"demo\"}\r\n\r\n"
                + "event: message.delta\ndata: broken-json\n\n";
        var events = new ArrayList<SseReader.Event>();
        new SseReader(json).read(bytes(wire), events::add);
        assertEquals(2, events.size());
        assertEquals("Привет", events.getFirst().data().path("text").asText());
    }

    @Test void errorTerminatesStreamAndEofDoesNotMeanSuccess() throws Exception {
        var events = new ArrayList<SseReader.Event>();
        new SseReader(json).read(bytes("event: error\ndata: {\"code\":\"server_error\"}\n\ninvalid\n"), events::add);
        assertEquals("error", events.getFirst().name());
        assertThrows(EOFException.class, () -> new SseReader(json).read(
                bytes("event: message.delta\ndata: {\"text\":\"часть\"}\n\n"), ignored -> {}));
    }

    @Test void actualHttpTransportSendsContractAndReusesIdentity() throws Exception {
        var received = new ArrayList<String>();
        var violation = new AtomicReference<Throwable>();
        HttpServer server = HttpServer.create(new InetSocketAddress("127.0.0.1", 0), 0);
        server.createContext("/api/v1/conversations/demo/messages", exchange -> {
            try {
                assertEquals("POST", exchange.getRequestMethod());
                assertEquals("application/json", exchange.getRequestHeaders().getFirst("Content-Type"));
                assertEquals("text/event-stream", exchange.getRequestHeaders().getFirst("Accept"));
                received.add(new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8));
                byte[] response = ("event: message.delta\ndata: {\"text\":\"Привет\"}\n\n"
                        + "event: usage\ndata: {\"cost\":null}\n\n"
                        + "event: turn.completed\ndata: {\"conversationId\":\"demo\"}\n\n").getBytes(StandardCharsets.UTF_8);
                exchange.getResponseHeaders().set("Content-Type", "text/event-stream; charset=utf-8");
                exchange.sendResponseHeaders(200, response.length);
                exchange.getResponseBody().write(response);
            } catch (Throwable e) { violation.set(e); }
            finally { exchange.close(); }
        });
        server.start();
        try {
            var client = new ConversationClient(URI.create("http://127.0.0.1:" + server.getAddress().getPort()),
                    json, new HttpTransport());
            for (String text : List.of("Привет \"мир\"\nстрока", "Продолжим")) {
                var events = new ArrayList<SseReader.Event>();
                client.send("demo", "student-123", text, events::add);
                assertEquals("Привет", events.getFirst().data().path("text").asText());
                assertTrue(events.get(1).data().path("cost").isNull());
            }
            if (violation.get() != null) throw new AssertionError(violation.get());
            assertEquals(2, received.size());
            assertEquals("student-123", json.readTree(received.getFirst()).path("userId").asText());
            assertEquals("Привет \"мир\"\nстрока", json.readTree(received.getFirst()).path("text").asText());
            assertEquals("student-123", json.readTree(received.getLast()).path("userId").asText());
        } finally { server.stop(0); }
    }

    @Test void httpErrorsAndWrongContentTypeDoNotEnterSseParser() {
        for (Transport transport : List.<Transport>of(
                request -> new Transport.Response(503, "application/json", bytes("unavailable")),
                request -> new Transport.Response(200, "application/json", bytes("{}")))) {
            var client = new ConversationClient(URI.create("http://localhost:5000"), json, transport);
            assertThrows(IOException.class, () -> client.send("demo", "student", "hello",
                    event -> fail("No events expected")));
        }
    }
}
