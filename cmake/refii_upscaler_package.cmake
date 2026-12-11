# Builds refii_upscaler (the Real-ESRGAN texture upscaler, src/upscaler) as a SEPARATE CMake
# project and stages it into Godot/build/<arch>/bin, so a desktop release carries it.
#
# WHY A SEPARATE PROJECT (decided 9 Dec 2026). Desktop releases ship the native library; the
# weights are not shipped (the launcher's Manage Models dialog downloads them on request, or adds
# them from a folder). The library cannot be built in this project: ncnn vendors its own glslang,
# and the ReXGlue SDK already defines the SPIRV, glslang and OSDependent targets, so
# REFII_BUILD_UPSCALER=ON dies at configure on duplicate targets. An ExternalProject configures
# src/upscaler on its own, in its own binary directory, so ncnn's glslang never meets the SDK's.
#
# DESKTOP ONLY. Android keeps the classical resampler (no model manager there), and macOS is not a
# release target for this library yet. With REFII_BUILD_UPSCALER on, the in-tree target already
# stages the library, so this stays out of the way. Windows ARM64 is skipped for now too: clang
# crashes compiling ncnn's ARM layers there (see refii_add_upscaler_package), so that release uses
# the classical resampler.

include_guard(GLOBAL)

option(REFII_PACKAGE_UPSCALER "Build refii_upscaler standalone and stage it for desktop releases" ON)

# Adds refii_upscaler_standalone and makes refii_package depend on it. Call after
# refii_define_godot_export_target(), which defines refii_package.
#
# REFII_UPSCALER_SOURCE_DIR overrides where src/upscaler is (default: the main source tree's);
# the ncnn checkout is found beside it, at <source>/../thirdparty/ncnn, as src/upscaler itself
# expects. A wrapper project uses it to configure this module outside the main build.
function(refii_add_upscaler_package)
    if(NOT REFII_PACKAGE_UPSCALER OR REFII_BUILD_UPSCALER)
        return()
    endif()

    # Windows and Linux desktops only. A phone build is excluded here too: its CMAKE_SYSTEM_NAME is
    # "Android", never "Linux".
    if(NOT (WIN32 OR CMAKE_SYSTEM_NAME STREQUAL "Linux"))
        return()
    endif()

    # Windows ARM64 is skipped until ncnn compiles there. clang 22.1.8 on the windows-11-arm runner
    # dies in the backend while building ncnn's ARM layers:
    #   fatal error: error in backend: Failed to evaluate function length in SEH unwind info
    #   (layer/arm/convolution_arm.cpp, convolution_arm_asimdhp.cpp)
    # That is an LLVM backend crash, not a source error. Revisit with a newer LLVM.
    if(WIN32 AND (REFII_GODOT_ARCH STREQUAL "arm64"
            OR CMAKE_SYSTEM_PROCESSOR MATCHES "^([Aa][Rr][Mm]64|[Aa][Aa][Rr][Cc][Hh]64)$"
            OR CMAKE_GENERATOR_PLATFORM MATCHES "^[Aa][Rr][Mm]64"))
        message(STATUS "Refii: the upscaler is skipped on Windows ARM64 (clang backend crash building "
            "ncnn's ARM layers, 'Failed to evaluate function length in SEH unwind info'). "
            "This build uses the classical resampler.")
        return()
    endif()

    if(NOT TARGET refii_package)
        # Godot staging is off (REFII_STAGE_GODOT_BUILD), so there is no release to put it in.
        return()
    endif()

    if(REFII_UPSCALER_SOURCE_DIR)
        set(_source "${REFII_UPSCALER_SOURCE_DIR}")
    else()
        set(_source "${CMAKE_SOURCE_DIR}/src/upscaler")
    endif()

    get_filename_component(_ncnn "${_source}/../thirdparty/ncnn" ABSOLUTE)
    if(NOT EXISTS "${_ncnn}/CMakeLists.txt" OR NOT EXISTS "${_ncnn}/glslang/CMakeLists.txt")
        string(CONCAT _how
            "src/thirdparty/ncnn or its glslang submodule is empty, so refii_upscaler cannot be built. Run:\n"
            "  git submodule update --init src/thirdparty/ncnn\n"
            "  (cd src/thirdparty/ncnn && git submodule update --init glslang)")
        if(REFII_PACKAGE)
            # A release must include the library: failing here beats shipping a build whose
            # neural upscaler is silently missing.
            message(FATAL_ERROR ${_how})
        endif()

        message(STATUS "Refii: ${_how}\nThe upscaler is left out of this build.")
        return()
    endif()

    set(_args
        -DCMAKE_BUILD_TYPE=Release
        -DREFII_GODOT_ARCH=${REFII_GODOT_ARCH}
        -DREFII_UPSCALER_STAGE_DIR=${REFII_GODOT_BUILD_BIN_DIR})

    # The same toolchain as the main build, forwarded only when the main build set it.
    foreach(_var
            CMAKE_C_COMPILER
            CMAKE_CXX_COMPILER
            CMAKE_MAKE_PROGRAM
            CMAKE_TOOLCHAIN_FILE
            CMAKE_C_COMPILER_LAUNCHER
            CMAKE_CXX_COMPILER_LAUNCHER
            CMAKE_MSVC_RUNTIME_LIBRARY)
        if(DEFINED ${_var} AND NOT "${${_var}}" STREQUAL "")
            list(APPEND _args "-D${_var}=${${_var}}")
        endif()
    endforeach()

    set(_platform)
    if(CMAKE_GENERATOR_PLATFORM)
        set(_platform CMAKE_GENERATOR_PLATFORM "${CMAKE_GENERATOR_PLATFORM}")
    endif()

    set(_binary "${CMAKE_BINARY_DIR}/upscaler-standalone")

    include(ExternalProject)
    ExternalProject_Add(refii_upscaler_standalone
        SOURCE_DIR "${_source}"
        BINARY_DIR "${_binary}"
        CMAKE_GENERATOR "${CMAKE_GENERATOR}"
        ${_platform}
        CMAKE_ARGS ${_args}
        # refii_upscaler_stage, not refii_upscaler: the stage target copies the library into the
        # bin directory on every build, so a wiped or stale Godot/build/<arch>/bin is put right
        # even when nothing needed recompiling.
        BUILD_COMMAND ${CMAKE_COMMAND} --build "${_binary}" --target refii_upscaler_stage --config Release
        INSTALL_COMMAND ""
        EXCLUDE_FROM_ALL TRUE
        # Run the inner build every time. With FALSE, ExternalProject only rebuilt after its own
        # stamp files changed, so an edit under src/upscaler shipped the old library. An inner
        # build with nothing to do costs a second or two.
        BUILD_ALWAYS TRUE
        USES_TERMINAL_CONFIGURE TRUE
        USES_TERMINAL_BUILD TRUE)

    # The export mirrors Godot/build/<arch>/bin, where src/upscaler stages the library.
    add_dependencies(refii_package refii_upscaler_standalone)
    message(STATUS "Refii: refii_upscaler is built standalone in ${_binary} and packaged with the release")
endfunction()
