#!/bin/sh
# Local pre-push check of the frontend: the same steps as .github/workflows/frontend.yml.
# It does not stop at the first failure: every step runs and the failed ones are listed at the end.

failed=""

run_step() {
    name="$1"
    shift
    echo
    echo "=== $name ==="
    if "$@"; then
        echo "OK: $name"
    else
        echo "FALLÓ: $name"
        failed="$failed|$name"
    fi
}

run_step "Tipado (typecheck)" npm run typecheck
run_step "Lint (mobile, web, desktop y paquetes)" npm run lint
run_step "Formato (Prettier)" npm run format:check
# The container shares the CPU with the other services: the slowest UI tests exceed the 20 s default.
run_step "Pruebas (Jest)" npm test -- --ci --testTimeout=90000

echo
echo "=============================="
echo " Verificación del frontend"
echo "=============================="
if [ -z "$failed" ]; then
    echo "LISTO PARA SUBIR"
    exit 0
fi

echo "NO SUBIR. Pasos que fallaron:"
echo "$failed" | tr '|' '\n' | sed '/^$/d; s/^/  - /'
exit 1
