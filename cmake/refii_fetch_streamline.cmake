# Fetches the NVIDIA files a package on the patched engine needs (REFII_RTX_TEMPLATE): Streamline, DLSS, Frame
# Generation and Reflex, with their licences. Nothing else runs this, and the files are never committed.
#
# Only the production DLLs the engine loads are taken. The archive also holds development builds that draw a
# watermark, and plugins we do not use.

include_guard(GLOBAL)

set(REFII_STREAMLINE_VERSION "2.14.16")
set(REFII_STREAMLINE_SHA256 "32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b")

# Leaves the files in <cache_dir>/streamline-<version> and sets <out_dir> to it.
function(refii_fetch_streamline cache_dir out_dir)
    set(_dest "${cache_dir}/streamline-${REFII_STREAMLINE_VERSION}")
    set(${out_dir} "${_dest}" PARENT_SCOPE)
    if(EXISTS "${_dest}")
        return()
    endif()

    set(_file "streamline-sdk-v${REFII_STREAMLINE_VERSION}.zip")
    set(_archive "${cache_dir}/${_file}")
    file(MAKE_DIRECTORY "${cache_dir}")
    message(STATUS "Fetching ${_file} (NVIDIA, 276 MB)")
    # An archive that is already there and has the right hash is not downloaded again.
    file(DOWNLOAD
         "https://github.com/NVIDIA-RTX/Streamline/releases/download/v${REFII_STREAMLINE_VERSION}/${_file}"
         "${_archive}"
         EXPECTED_HASH SHA256=${REFII_STREAMLINE_SHA256}
         TLS_VERIFY ON
         SHOW_PROGRESS)

    set(_work "${cache_dir}/extract-streamline")
    file(REMOVE_RECURSE "${_work}")
    file(ARCHIVE_EXTRACT INPUT "${_archive}" DESTINATION "${_work}"
         PATTERNS "bin/x64/*" "license.txt" "3rd-party-licenses.md")

    # Filled beside its final name and renamed last, so an interrupted run leaves nothing that looks complete.
    set(_part "${_dest}.part")
    file(REMOVE_RECURSE "${_part}")
    file(MAKE_DIRECTORY "${_part}")
    foreach(_name
            bin/x64/sl.interposer.dll bin/x64/sl.common.dll bin/x64/sl.dlss.dll bin/x64/sl.dlss_g.dll
            bin/x64/sl.reflex.dll bin/x64/sl.pcl.dll bin/x64/nvngx_dlss.dll bin/x64/nvngx_dlssg.dll
            bin/x64/nvngx_dlss.license.txt bin/x64/reflex.license.txt 3rd-party-licenses.md)
        file(COPY "${_work}/${_name}" DESTINATION "${_part}")
    endforeach()
    file(COPY_FILE "${_work}/license.txt" "${_part}/streamline.license.txt")
    file(RENAME "${_part}" "${_dest}")
    file(REMOVE_RECURSE "${_work}")
endfunction()
