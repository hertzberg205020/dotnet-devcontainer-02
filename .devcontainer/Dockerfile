FROM mcr.microsoft.com/devcontainers/dotnet:1-8.0-bookworm

# 移除已失效金鑰的 Yarn APT 來源，避免後續 feature 安裝時 apt-get update 失敗
RUN rm -f /etc/apt/sources.list.d/yarn.list
