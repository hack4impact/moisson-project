FROM postgres:17-bookworm

RUN apt-get update \
    && apt-get install --yes --no-install-recommends age \
    && rm -rf /var/lib/apt/lists/*

COPY backup.sh /usr/local/bin/backup.sh

USER postgres
ENTRYPOINT ["backup.sh"]
