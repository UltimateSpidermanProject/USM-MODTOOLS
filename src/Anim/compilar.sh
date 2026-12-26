#!/bin/sh
# usm_anim.dll (64 bits). En Linux o WSL: sudo apt install g++-mingw-w64-x86-64; sh compilar.sh
cd "$(dirname "$0")" && x86_64-w64-mingw32-g++ -std=c++20 -O2 -DNDEBUG -Wall -Wextra -I. -shared -static -static-libgcc -static-libstdc++ -s \
  usm_anim.cpp format/*.cpp core/*.cpp -o usm_anim.dll && echo listo
