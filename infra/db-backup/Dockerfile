FROM postgres:17-bookworm

RUN apt-get update \
    && apt-get install --yes --no-install-recommends age \
    && rm -rf /var/lib/apt/lists/*

# Certificate authority of the Supabase servers, to check that the database is the real one.
COPY supabase-ca.crt /etc/moisson/supabase-ca.crt
COPY backup.sh restore.sh /usr/local/bin/

USER postgres
ENTRYPOINT ["backup.sh"]
