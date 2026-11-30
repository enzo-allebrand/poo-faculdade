# Stage 1: Build multi-modulo Maven (Quarkus + Java 17)
FROM maven:3.9.9-eclipse-temurin-17-alpine AS build
WORKDIR /src

COPY pom.xml ./
COPY domain/ domain/
COPY implementation/ implementation/
COPY application/ application/
COPY infra/ infra/
COPY web/ web/

RUN mvn -B -pl web -am package -DskipTests

# Stage 2: Runtime enxuto (JRE 17 Alpine)
FROM eclipse-temurin:17-jre-alpine AS runtime
WORKDIR /app

RUN apk add --no-cache tzdata \
    && addgroup -g 1001 -S app \
    && adduser -u 1001 -S app -G app

ENV TZ=America/Sao_Paulo \
    JAVA_OPTS_APPEND="-Xms128m -Xmx256m"

COPY --from=build --chown=app:app /src/web/target/quarkus-app/lib/ /app/lib/
COPY --from=build --chown=app:app /src/web/target/quarkus-app/*.jar /app/
COPY --from=build --chown=app:app /src/web/target/quarkus-app/app/ /app/app/
COPY --from=build --chown=app:app /src/web/target/quarkus-app/quarkus/ /app/quarkus/

USER 1001
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "exec java $JAVA_OPTS_APPEND -Dquarkus.http.host=0.0.0.0 -jar /app/quarkus-run.jar"]
