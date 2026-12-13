FROM caddy:2-alpine

COPY Caddyfile /etc/caddy/Caddyfile
COPY index.html descargas.html logo.png /srv/
COPY descargas_ponceano/ /srv/descargas_ponceano/
COPY rifa/ /srv/rifa/
COPY suscripcion/ /srv/suscripcion/
