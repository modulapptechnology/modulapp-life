#!/bin/sh
# Local pre-push check of the backend: the same steps as .github/workflows/backend.yml.
# It does not stop at the first failure: every step runs and the failed ones are listed at the end.

failed=""
log="$(mktemp)"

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

# A test project passes only if it exits with 0 and skips nothing: without a test database the tests
# that need it are skipped and the result would be green without having tested anything.
run_tests() {
    project="$1"
    dotnet test "tests/$project/Life.$project.csproj" --configuration Release --no-build > "$log" 2>&1
    code=$?
    cat "$log"
    if [ "$code" -ne 0 ]; then
        return 1
    fi
    if grep -Eq '(Skipped|Omitido): *[1-9]' "$log"; then
        echo "Hay pruebas omitidas en $project: ninguna prueba con base de datos puede omitirse."
        return 1
    fi
}

check_test_database() {
    if [ -z "$ConnectionStrings__Test" ]; then
        echo "Falta ConnectionStrings__Test: sin la base de pruebas las pruebas de integración se omitirían."
        return 1
    fi
}

run_step "Base de datos de pruebas configurada" check_test_database
run_step "Formato (.editorconfig)" dotnet format life-backend.slnx --no-restore --verify-no-changes
# --no-incremental forces a full compile: an up-to-date build would not report the warnings again.
run_step "Analizadores y reglas de estilo (advertencias como errores)" \
    dotnet build life-backend.slnx --no-restore --configuration Release --no-incremental -warnaserror
run_step "Domain.Tests" run_tests Domain.Tests
run_step "Application.Tests" run_tests Application.Tests
run_step "Support.Tests" run_tests Support.Tests
run_step "API.Tests" run_tests API.Tests
run_step "Infrastructure.Tests" run_tests Infrastructure.Tests
run_step "Flows.Tests" run_tests Flows.Tests

rm -f "$log"
echo
echo "=============================="
echo " Verificación del backend"
echo "=============================="
if [ -z "$failed" ]; then
    echo "LISTO PARA SUBIR"
    exit 0
fi

echo "NO SUBIR. Pasos que fallaron:"
echo "$failed" | tr '|' '\n' | sed '/^$/d; s/^/  - /'
exit 1
