# Stages our own Godot editor, which takes the release export, and the export template it fuses with the PCK.
#
# THE ENGINE IS OURS: Godot 4.9 at a pinned development commit with the patches in tools/godot-engine, which that
# folder's build.py makes. It writes the two archives below, laid out as Godot's own releases are. There are two ways
# to hand them to a build:
#
#   REFII_GODOT_ENGINE_DIR   a folder they are in, as build.py's --out leaves them. Used as they are: whoever built them
#                            knows what they are, and two builds of one source do not come out the same to the byte. The
#                            environment variable of that name does the same.
#   REFII_GODOT_BASE_URL     where they are published. Downloaded into the cache and checked against the SHA-256 below.
#
# THE EXPORT NEEDS AN EDITOR, not a runtime. Godot's export logic lives in the editor build, and there is no smaller
# one: `--headless`, which refii_godot_export.cmake passes, is a RUNTIME FLAG on the ordinary editor binary.
#
# NOT COMMITTED. GitHub rejects any file over 100 MB, and both archives are bigger. The version, the patches and the
# hashes are what git tracks, and a build without the artefact fails naming what it wanted.
#
# ONLY THE TEMPLATE THIS TREE EXPORTS is staged. The .tpz carries every platform, and a build tree exports one platform
# and one architecture -- the natives are per-arch and cannot be cross-staged (see refii_godot_export.cmake).

cmake_minimum_required(VERSION 3.24)

set(REFII_GODOT_VERSION "4.9-refii")

# The .NET build, because Godot/refii-launcher.csproj is C# against Godot.NET.Sdk/4.9.0-refii and
# project.godot lists "C#" in its features. The non-.NET editor cannot export this project.
set(REFII_GODOT_FLAVOUR "mono")

# The directory name Godot looks for templates under, from the .tpz's own version.txt rather
# than assembled from the version string. It is NOT derivable by concatenation -- the flavour
# suffix and the release status are both in it -- and getting it wrong produces "no export
# template found" at the end of a long build instead of at configure time.
set(REFII_GODOT_TEMPLATE_DIR "4.9.refii.mono")

if(NOT REFII_GODOT_ENGINE_DIR AND DEFINED ENV{REFII_GODOT_ENGINE_DIR})
    set(REFII_GODOT_ENGINE_DIR "$ENV{REFII_GODOT_ENGINE_DIR}")
endif()

# Empty until the archives are published; then this and the hashes below change together. .github/workflows/engine.yml
# builds them and publishes them as the release "engine-4.9-refii", so the address is
# https://github.com/<owner>/<repository>/releases/download/engine-4.9-refii and the hashes are in its SHA256SUMS.
if(NOT DEFINED REFII_GODOT_BASE_URL)
    set(REFII_GODOT_BASE_URL "")
endif()

# The editor archive for the HOST that runs the export, and its SHA-256.
#
# Only the hosts we actually package from are listed. Another host is a hard error naming
# REFII_GODOT_EXECUTABLE, because silently falling back to whatever Godot is on PATH is how a
# release gets exported by an editor nobody chose.
function(_refii_godot_editor_spec platform arch out_file out_sha)
    set(_s "")
    if(platform STREQUAL "windows" AND arch STREQUAL "x86_64")
        set(_f "Godot_v${REFII_GODOT_VERSION}_${REFII_GODOT_FLAVOUR}_win64.zip")
    elseif(platform STREQUAL "windows" AND arch STREQUAL "arm64")
        set(_f "Godot_v${REFII_GODOT_VERSION}_${REFII_GODOT_FLAVOUR}_windows_arm64.zip")
    elseif(platform STREQUAL "linux" AND arch STREQUAL "x86_64")
        set(_f "Godot_v${REFII_GODOT_VERSION}_${REFII_GODOT_FLAVOUR}_linux_x86_64.zip")
    elseif(platform STREQUAL "linux" AND arch STREQUAL "arm64")
        set(_f "Godot_v${REFII_GODOT_VERSION}_${REFII_GODOT_FLAVOUR}_linux_arm64.zip")
    else()
        message(FATAL_ERROR
            "No Godot editor for host ${platform}-${arch}. Build one from tools/godot-engine and add it to "
            "cmake/refii_fetch_godot.cmake, or set REFII_GODOT_EXECUTABLE to one you have already.")
    endif()

    set(${out_file} "${_f}" PARENT_SCOPE)
    set(${out_sha} "${_s}" PARENT_SCOPE)
endfunction()

# One archive carries every platform's templates, so it is pinned once.
function(_refii_godot_templates_spec out_file out_sha)
    set(${out_file}
        "Godot_v${REFII_GODOT_VERSION}_${REFII_GODOT_FLAVOUR}_export_templates.tpz"
        PARENT_SCOPE)
    set(${out_sha} "" PARENT_SCOPE)
endfunction()

# The name the export TARGET platform's release template has inside the .tpz. Windows and
# Linux disagree about the separator before the architecture, which is why this is a table
# and not a format string.
function(_refii_godot_template_name platform arch out_name)
    if(platform STREQUAL "windows")
        set(_n "windows_release_${arch}.exe")
    elseif(platform STREQUAL "linux")
        set(_n "linux_release.${arch}")
    else()
        message(FATAL_ERROR "No export template mapping for ${platform}-${arch}")
    endif()
    set(${out_name} "${_n}" PARENT_SCOPE)
endfunction()

# Where the executable lands inside <dest>. Separate because the already-staged check needs it
# before anything has been extracted.
function(_refii_godot_binary_path platform arch dest out_binary)
    if(platform STREQUAL "windows")
        # THE CONSOLE BUILD. The plain .exe is a GUI-subsystem binary: run headless from a
        # build it still detaches from the console, so --export-release prints nothing and a
        # failed export is indistinguishable from a slow one. The console wrapper writes to
        # the terminal it was started from, which is what makes a packaging failure readable
        # in the build log. It is a wrapper -- it needs the GUI executable beside it, which
        # staging the whole tree already guarantees.
        # Same naming split as the archives: "win64" on x86_64, "windows_arm64" on ARM64.
        if(arch STREQUAL "arm64")
            file(GLOB _candidates "${dest}/Godot_v*_windows_arm64_console.exe")
        else()
            file(GLOB _candidates "${dest}/Godot_v*_win64_console.exe")
        endif()
    else()
        # Linux is uniform: Godot_v<ver>_mono_linux.<arch>, and there is no console variant.
        file(GLOB _candidates "${dest}/Godot_v*_linux.${arch}")
    endif()

    # list(GET) is a hard error on an empty list, so the not-staged fallback has to be the
    # default rather than a correction after the fact -- the caller relies on this returning
    # a path that simply does not exist when nothing has been staged yet.
    set(_binary "${dest}/godot-not-staged")
    if(_candidates)
        list(GET _candidates 0 _binary)
    endif()
    set(${out_binary} "${_binary}" PARENT_SCOPE)
endfunction()

# Finds <file> in REFII_GODOT_ENGINE_DIR, or downloads it into <cache_dir> unless a copy with the right hash is there.
# <out_id> receives what identifies this copy, for the stamp: its hash, or for a local one its path and time.
function(_refii_godot_archive file sha cache_dir out_path out_id)
    if(REFII_GODOT_ENGINE_DIR)
        set(_archive "${REFII_GODOT_ENGINE_DIR}/${file}")
        if(NOT EXISTS "${_archive}")
            message(FATAL_ERROR
                "REFII_GODOT_ENGINE_DIR (${REFII_GODOT_ENGINE_DIR}) has no ${file}. "
                "tools/godot-engine/README.md says how to build it.")
        endif()
        file(TIMESTAMP "${_archive}" _time "%s")
        set(${out_path} "${_archive}" PARENT_SCOPE)
        set(${out_id} "${_archive}@${_time}" PARENT_SCOPE)
        return()
    endif()

    if(NOT REFII_GODOT_BASE_URL OR NOT sha)
        message(FATAL_ERROR
            "The engine this game needs, ${file}, is not published for download. Build it with "
            "tools/godot-engine/build.py (its README has the steps) and set REFII_GODOT_ENGINE_DIR to its output "
            "folder.")
    endif()

    file(MAKE_DIRECTORY "${cache_dir}")
    set(_archive "${cache_dir}/${file}")

    if(EXISTS "${_archive}")
        file(SHA256 "${_archive}" _have)
        if(NOT _have STREQUAL sha)
            message(STATUS "Cached ${file} has the wrong hash; refetching")
            file(REMOVE "${_archive}")
        endif()
    endif()

    if(NOT EXISTS "${_archive}")
        message(STATUS "Downloading ${file}")
        file(DOWNLOAD
             "${REFII_GODOT_BASE_URL}/${file}"
             "${_archive}"
             EXPECTED_HASH SHA256=${sha}
             SHOW_PROGRESS
             STATUS _status)
        list(GET _status 0 _code)
        if(NOT _code EQUAL 0)
            list(GET _status 1 _reason)
            file(REMOVE "${_archive}")
            message(FATAL_ERROR "Could not download ${file}: ${_reason}")
        endif()
    endif()

    set(${out_path} "${_archive}" PARENT_SCOPE)
    set(${out_id} "${sha}" PARENT_SCOPE)
endfunction()

# Stages the editor for <host_platform>-<host_arch> into <dest>, together with the release
# template for <target_platform>-<target_arch>, and reports the binary through <out_binary>.
function(refii_fetch_godot host_platform host_arch
                           target_platform target_arch
                           dest cache_dir out_binary)
    _refii_godot_editor_spec("${host_platform}" "${host_arch}" _editor_file _editor_sha)
    _refii_godot_templates_spec(_templates_file _templates_sha)
    _refii_godot_template_name("${target_platform}" "${target_arch}" _template_name)

    set(_stamp "${dest}/.refii-godot-stamp")

    # With no source for the archives named, one staged earlier from this version is as good as it gets.
    if(NOT REFII_GODOT_ENGINE_DIR AND NOT REFII_GODOT_BASE_URL AND EXISTS "${_stamp}")
        file(READ "${_stamp}" _have)
        string(STRIP "${_have}" _have)
        string(FIND "${_have}" "${REFII_GODOT_VERSION} " _version_at)
        _refii_godot_binary_path("${host_platform}" "${host_arch}" "${dest}" _binary)
        if(_version_at EQUAL 0 AND EXISTS "${_binary}" AND
           EXISTS "${dest}/editor_data/export_templates/${REFII_GODOT_TEMPLATE_DIR}/${_template_name}")
            set(${out_binary} "${_binary}" PARENT_SCOPE)
            return()
        endif()
    endif()

    _refii_godot_archive("${_editor_file}" "${_editor_sha}" "${cache_dir}" _editor_archive _editor_id)
    _refii_godot_archive("${_templates_file}" "${_templates_sha}" "${cache_dir}" _templates_archive _templates_id)

    # The editor is staged whole and the template is added beside it, so the two steps are
    # not independent: re-extracting the editor would delete a template already placed. The
    # stamp records both archives, so a change to either re-does the whole thing.
    set(_want "${REFII_GODOT_VERSION} ${_editor_id} ${_templates_id} ${_template_name}")
    if(EXISTS "${_stamp}")
        file(READ "${_stamp}" _have)
        string(STRIP "${_have}" _have)
        if(_have STREQUAL _want)
            _refii_godot_binary_path("${host_platform}" "${host_arch}" "${dest}" _binary)
            if(EXISTS "${_binary}")
                set(${out_binary} "${_binary}" PARENT_SCOPE)
                return()
            endif()
        endif()
    endif()

    set(_work "${cache_dir}/extract-godot-${host_platform}-${host_arch}")
    file(REMOVE_RECURSE "${_work}")
    file(MAKE_DIRECTORY "${_work}")
    file(ARCHIVE_EXTRACT INPUT "${_editor_archive}" DESTINATION "${_work}")

    file(GLOB _root "${_work}/Godot_v*")
    if(NOT _root)
        message(FATAL_ERROR "Unexpected layout inside ${_editor_file}")
    endif()

    # THE WHOLE TREE, not just the executable. GodotSharp/ beside it carries the .NET API
    # assemblies the editor loads to build the C# project; an editor without it cannot open
    # a C# project at all, let alone export one.
    file(REMOVE_RECURSE "${dest}")
    file(MAKE_DIRECTORY "${dest}")
    file(COPY "${_root}/" DESTINATION "${dest}")

    _refii_godot_binary_path("${host_platform}" "${host_arch}" "${dest}" _binary)
    if(NOT EXISTS "${_binary}")
        message(FATAL_ERROR "Godot staged but ${_binary} is missing")
    endif()
    file(CHMOD "${_binary}"
         PERMISSIONS OWNER_READ OWNER_WRITE OWNER_EXECUTE
                     GROUP_READ GROUP_EXECUTE WORLD_READ WORLD_EXECUTE)

    # SELF-CONTAINED MODE. `._sc_` beside the executable makes Godot put its data directory
    # at <exe dir>/editor_data instead of %APPDATA%\Godot or ~/.local/share/godot
    # (editor/file_system/editor_paths.cpp:137). Without it the templates would have to be
    # installed into the machine's Godot profile, where they are invisible to this repository,
    # collide with any other Godot the developer has, and make the packaged output depend on
    # which machine ran it.
    file(WRITE "${dest}/._sc_" "")

    set(_template_dir "${dest}/editor_data/export_templates/${REFII_GODOT_TEMPLATE_DIR}")
    file(MAKE_DIRECTORY "${_template_dir}")

    set(_template_work "${cache_dir}/extract-godot-templates")
    file(REMOVE_RECURSE "${_template_work}")
    file(MAKE_DIRECTORY "${_template_work}")

    # The .tpz is a zip whatever the extension says, and CMake unpacks it by content. Its
    # entries all sit under templates/.
    file(ARCHIVE_EXTRACT INPUT "${_templates_archive}" DESTINATION "${_template_work}"
         PATTERNS "templates/${_template_name}" "templates/version.txt")

    if(NOT EXISTS "${_template_work}/templates/${_template_name}")
        message(FATAL_ERROR
            "${_templates_file} has no ${_template_name}; the export template naming for "
            "${target_platform}-${target_arch} has changed.")
    endif()

    file(COPY "${_template_work}/templates/${_template_name}"
         DESTINATION "${_template_dir}")
    file(COPY "${_template_work}/templates/version.txt" DESTINATION "${_template_dir}")
    file(CHMOD "${_template_dir}/${_template_name}"
         PERMISSIONS OWNER_READ OWNER_WRITE OWNER_EXECUTE
                     GROUP_READ GROUP_EXECUTE WORLD_READ WORLD_EXECUTE)

    file(REMOVE_RECURSE "${_work}" "${_template_work}")
    file(WRITE "${_stamp}" "${_want}\n")

    message(STATUS
        "Bundled Godot ${REFII_GODOT_VERSION} (${REFII_GODOT_FLAVOUR}) for "
        "${host_platform}-${host_arch}, with the ${target_platform}-${target_arch} "
        "release template")
    set(${out_binary} "${_binary}" PARENT_SCOPE)
endfunction()
