cmake_minimum_required(VERSION 3.15)

option(BUILD_TESTING "Build C++ unit tests" ON)
if(BUILD_TESTING)
    list(APPEND VCPKG_MANIFEST_FEATURES "tests")
endif()

project(DirectXTexWrapper LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

if(MSVC)
    set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>DLL")
endif()

set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin")
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bin")
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/lib")

add_library(DirectXTexWrapper SHARED DirectXTexWrapper.cpp)
target_include_directories(DirectXTexWrapper PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})

if(WIN32)
    target_compile_definitions(DirectXTexWrapper PRIVATE NOMINMAX)
endif()

find_package(directxtex CONFIG REQUIRED)
target_link_libraries(DirectXTexWrapper PRIVATE Microsoft::DirectXTex)

find_package(magic_enum CONFIG REQUIRED)
target_link_libraries(DirectXTexWrapper PRIVATE magic_enum::magic_enum)

include(CTest)
if(BUILD_TESTING)
    find_package(GTest CONFIG REQUIRED)
    include(GoogleTest)

    add_executable(DirectXTexWrapperTests tests/DirectXTexWrapperTests.cpp)
    if(WIN32)
        target_compile_definitions(DirectXTexWrapperTests PRIVATE NOMINMAX)
    endif()
    target_link_libraries(DirectXTexWrapperTests PRIVATE
        DirectXTexWrapper
        Microsoft::DirectXTex
        GTest::gtest
        GTest::gtest_main
    )

    gtest_discover_tests(DirectXTexWrapperTests)
endif()
