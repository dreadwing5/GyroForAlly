cmake_minimum_required(VERSION 3.20)
project(TR2013Gyro LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

include(FetchContent)
FetchContent_Declare(
    minhook
    GIT_REPOSITORY https://github.com/TsudaKageyu/minhook.git
    GIT_TAG        v1.3.3
)
# The v1.3.3 tag ships no CMakeLists.txt, so fetch the sources and build them ourselves.
FetchContent_GetProperties(minhook)
if(NOT minhook_POPULATED)
    FetchContent_Populate(minhook)
endif()
add_library(minhook STATIC
    ${minhook_SOURCE_DIR}/src/buffer.c
    ${minhook_SOURCE_DIR}/src/hook.c
    ${minhook_SOURCE_DIR}/src/trampoline.c
    ${minhook_SOURCE_DIR}/src/hde/hde32.c
)
target_include_directories(minhook PUBLIC ${minhook_SOURCE_DIR}/include)

add_library(TR2013Gyro SHARED src/main.cpp)

target_include_directories(TR2013Gyro PRIVATE
    ${CMAKE_SOURCE_DIR}/third_party
    ${CMAKE_SOURCE_DIR}/third_party/SDL3/include
)
# Full path to the import library so -static below can't make the linker skip it.
target_link_libraries(TR2013Gyro PRIVATE minhook ${CMAKE_SOURCE_DIR}/third_party/SDL3/lib/libSDL3.dll.a winmm ws2_32)

# Statically link MinGW runtimes so the .asi only depends on SDL3.dll + Windows system DLLs.
target_link_options(TR2013Gyro PRIVATE 
    -static -static-libgcc -static-libstdc++
)

set_target_properties(TR2013Gyro PROPERTIES PREFIX "" SUFFIX ".asi")
