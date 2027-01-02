# The userland of the guest `dotnet nbpf` boots: Microsoft's ASP.NET runtime image and, on it, the commands a test of a network program runs. CI builds it for
# amd64 and arm64 and publishes it to ghcr.io/aarani/nbpf-guest (.github/workflows/live-kernels.yml, eng/guest-image.cs) under a tag that is a hash of this file.
# The tool carries the file and asks for that tag, so whatever changes what is installed has to be written here. eng/bump-guest-pins.cs moves the pins below
# (docs/guest-image-and-test-runner-pins.md).
#
# Where the source of what it holds is:
#   - Ubuntu's packages, those of the base image and those installed below: the source package of each installed version (`dpkg-query -W` in the image lists
#     them), in the archive as it was at SNAPSHOT, https://snapshot.ubuntu.com/ubuntu/<SNAPSHOT>/pool/;
#   - bpftool: https://github.com/libbpf/bpftool, the tag v<BPFTOOL_VERSION> with its submodule libbpf;
#   - the base image and the .NET in it: https://github.com/dotnet/dotnet-docker and https://github.com/dotnet/dotnet.
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb AS base

# libbpf's own build of bpftool, which is static; Ubuntu ships bpftool only inside a kernel's tools package.
FROM base AS bpftool
ARG TARGETARCH
ARG BPFTOOL_VERSION=7.8.1
ARG BPFTOOL_SHA256_AMD64=112026bbdf48d0d00ccfc4926e59878d47943f97c197f959f110abe29c898ddc
ARG BPFTOOL_SHA256_ARM64=678cc6fdc545f6baf9fc80bbca3ab4cb0efcd3f4d814c6fada00ca0987a4c6b0
ADD https://github.com/libbpf/bpftool/releases/download/v${BPFTOOL_VERSION}/bpftool-v${BPFTOOL_VERSION}-${TARGETARCH}.tar.gz /tmp/bpftool.tar.gz
RUN set -eu; \
    case "$TARGETARCH" in \
        amd64) sum="$BPFTOOL_SHA256_AMD64" ;; \
        arm64) sum="$BPFTOOL_SHA256_ARM64" ;; \
        *) echo "no bpftool is pinned for $TARGETARCH" >&2; exit 1 ;; \
    esac; \
    echo "$sum  /tmp/bpftool.tar.gz" | sha256sum -c -; \
    mkdir /out; \
    tar -xzf /tmp/bpftool.tar.gz -C /out bpftool; \
    chmod 755 /out/bpftool

FROM base
LABEL org.opencontainers.image.source=https://github.com/aarani/nBPF
ARG SNAPSHOT=20270101T000000Z
# apt reads Ubuntu's archive as it was at SNAPSHOT, so that this file gives the same packages whenever it is built, and checks it with the archive's signature.
# snapshot.ubuntu.com answers with 503 for minutes at a time now and then, longer than apt's own retries last.
RUN set -eu; \
    . /etc/os-release; \
    rm -f /etc/apt/sources.list /etc/apt/sources.list.d/*; \
    printf 'Types: deb\nURIs: https://snapshot.ubuntu.com/ubuntu/%s\nSuites: %s %s-updates %s-security\nComponents: main universe\nSigned-By: /usr/share/keyrings/ubuntu-archive-keyring.gpg\n' \
        "$SNAPSHOT" "$VERSION_CODENAME" "$VERSION_CODENAME" "$VERSION_CODENAME" > /etc/apt/sources.list.d/ubuntu.sources; \
    for attempt in 1 2 3 4 5; do \
        apt-get -o Acquire::Check-Valid-Until=false -o Acquire::Retries=5 -o APT::Update::Error-Mode=any update \
            && DEBIAN_FRONTEND=noninteractive apt-get -o Acquire::Retries=5 install -y --no-install-recommends ethtool iproute2 iptables iputils-ping kmod nftables && break; \
        [ "$attempt" != 5 ] || exit 1; \
        sleep $((attempt * 30)); \
    done; \
    rm -rf /var/lib/apt/lists/* /var/cache/apt/*.bin /var/log/apt /var/log/dpkg.log
COPY --from=bpftool /out/bpftool /usr/sbin/bpftool
