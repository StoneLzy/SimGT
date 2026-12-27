#!/bin/zsh
# Optional authoring tools. They are not required to open a restored Unity project.
set -eu
cd "${0:A:h}/.."
mkdir -p .work/qa/music .work/logs
if command -v uv >/dev/null; then
    [[ -x .work/venv/bin/python ]] || uv venv --python 3.11 .work/venv
    uv pip install --python .work/venv/bin/python -r SourceArt/requirements.txt
else
    [[ -x .work/venv/bin/python ]] || python3.11 -m venv .work/venv
    .work/venv/bin/python -m pip install -r SourceArt/requirements.txt
fi
if [[ ! -e .work/py ]]; then
    cat > .work/py <<'EOF'
#!/bin/zsh
export OPENBLAS_NUM_THREADS=1 VECLIB_MAXIMUM_THREADS=1
exec .work/venv/bin/python "$@"
EOF
    chmod +x .work/py
fi
.work/py -c 'import bpy, numpy, pyproj; print("Blender", bpy.app.version_string)'
