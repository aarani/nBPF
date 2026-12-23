---
title: Before you start
sidebar_position: 0
---

# Before you start

This page gets you two empty projects that build. It takes about five minutes.

## What you need

- **A Linux machine, 5.15 or newer, where you are root.** Check with `uname -r`. A virtual machine is the best choice while you
  learn. The programs of this tutorial only watch, or act on the loopback interface, but you will soon write your own, and a
  network program attached to the wrong interface can cut your connection to the machine.
- **The kernel's type information**, which the common distributions have: `ls /sys/kernel/btf/vmlinux` should show the file.
- **The .NET 10 SDK.** Check with `dotnet --version`.

On macOS or Windows you can write and build everything, because building needs no kernel. To *run* it you need Linux: a virtual
machine will do.

You do not need clang, LLVM, libbpf or kernel headers.

## Make the two projects

An nBPF solution has a project for the programs that run in the kernel, and a project for the application that loads them
([why](../concepts/how-it-fits-together.md)).

```bash
mkdir nbpf-tutorial && cd nbpf-tutorial

dotnet new classlib -n Kernel
rm Kernel/Class1.cs
dotnet add Kernel package Nbpf.Kernel.All --version 0.1.0-preview.5

dotnet new console -n Host
dotnet add Host package Nbpf.Userspace.All --version 0.1.0-preview.5
dotnet add Host reference Kernel
```

Now open `Kernel/Kernel.csproj` and make it this. The only addition is `NoWarn`: a map is declared as a field that nothing
assigns, which the C# compiler would otherwise warn about.

<!-- sample: examples/Tutorial/Kernel/Kernel.csproj -->
```xml title="Kernel/Kernel.csproj"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <!-- A map is a field with no initializer: the nBPF compiler gives it its meaning. -->
    <NoWarn>CS0649;CS8618</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Nbpf.Kernel.All" Version="0.1.0-preview.5" />
  </ItemGroup>
</Project>
```

`Host/Host.csproj` needs no change. It should look like this:

<!-- sample: examples/Tutorial/Host.Hello/Host.csproj -->
```xml title="Host/Host.csproj"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Kernel/Kernel.csproj" />
    <PackageReference Include="Nbpf.Userspace.All" Version="0.1.0-preview.5" />
  </ItemGroup>
</Project>
```

## Check that it builds

```bash
dotnet build Host
```

This builds `Kernel` first, because `Host` references it. There are no programs yet, so nothing interesting happens, but the
packages are now restored and you know the setup works.

## How you will run things

Loading a program into the kernel needs root. Build as yourself and run the result with `sudo`:

```bash
dotnet build Host
sudo dotnet Host/bin/Debug/net10.0/Host.dll
```

Do not use `sudo dotnet run`: it would build as root and leave files in your project that you can no longer change.

:::tip If sudo cannot find dotnet
`sudo` uses its own `PATH`. Give it the full path: `sudo "$(which dotnet)" Host/bin/Debug/net10.0/Host.dll`.
:::

Next: [your first program](hello.md).
