# Changelog

## [2.0.0](https://github.com/andregabrielmelo/Redakas.EntityFrameworkCore/compare/v1.0.1...v2.0.0) (2026-12-16)


### ⚠ BREAKING CHANGES

* IHasTimestamps and IHasOptimisticLock move from the Redakas.SharedKernel namespace, and the registration methods from Redakas.EntityFrameworkCore, to Redakas.EntityFrameworkCore.Behaviors. Add a using for it and recompile.

### Features

* move everything into Redakas.EntityFrameworkCore.Behaviors ([5b11e3e](https://github.com/andregabrielmelo/Redakas.EntityFrameworkCore/commit/5b11e3eabfa63ac52f0f93a8096b148dce0bb074))

## [1.0.1](https://github.com/andregabrielmelo/Redakas.EntityFrameworkCore/compare/v1.0.0...v1.0.1) (2026-12-16)


### Bug Fixes

* raise the root for changes the interceptors missed ([51f74f6](https://github.com/andregabrielmelo/Redakas.EntityFrameworkCore/commit/51f74f6f683a69b6f00374d947dde790a6038006))
* raise the root for changes the interceptors missed ([3766933](https://github.com/andregabrielmelo/Redakas.EntityFrameworkCore/commit/37669330200e87c5e32bb381eca9dfbca27e411d))
