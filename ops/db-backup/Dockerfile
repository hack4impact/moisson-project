FROM postgres:17-bookworm

RUN apt-get update \
    && apt-get install --yes --no-install-recommends age ca-certificates curl \
    && rm -rf /var/lib/apt/lists/*

COPY backup.sh restore.sh /usr/local/bin/

USER postgres
ENTRYPOINT ["backup.sh"]
