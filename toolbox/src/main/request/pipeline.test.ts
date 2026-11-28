import { describe, expect, it } from 'vitest'
import { createEmptyRequest } from '@shared/defaults'
import type { HeaderTemplate, KeyValueItem } from '@shared/types'
import { buildRequestHeaders, buildRequestUrl } from './pipeline'

function row(id: string, key: string, value: string, enabled = true): KeyValueItem {
  return { id, enabled, key, value }
}

function template(id: string, name: string, headers: KeyValueItem[]): HeaderTemplate {
  return { id, name, headers }
}

describe('buildRequestHeaders', () => {
  const variables = { token: 'secret-token', tenant: 'acme' }

  it('appends template headers and interpolates variables', () => {
    const request = createEmptyRequest()
    request.headers = [row('request-1', 'X-Request', 'manual')]
    const headers = buildRequestHeaders(
      request,
      [
        template('template-1', '通用', [
          row('template-1-1', 'Authorization', 'Bearer {{token}}'),
          row('template-1-2', 'X-Tenant', '{{tenant}}')
        ])
      ],
      variables
    )

    expect(headers).toEqual({
      Authorization: 'Bearer secret-token',
      'X-Tenant': 'acme',
      'X-Request': 'manual'
    })
  })

  it('lets request headers override template headers case-insensitively', () => {
    const request = createEmptyRequest()
    request.headers = [row('request-1', 'x-tenant', 'request-tenant')]
    const headers = buildRequestHeaders(
      request,
      [
        template('template-1', '通用', [row('template-1-1', 'X-Tenant', '{{tenant}}')]),
        template('template-2', '覆盖', [row('template-2-1', 'X-Other', 'two')])
      ],
      variables
    )

    expect(
      Object.entries(headers).find(([key]) => key.toLowerCase() === 'x-tenant')?.[1]
    ).toBe('request-tenant')
    expect(headers['X-Other']).toBe('two')
  })

  it('skips disabled or empty template rows', () => {
    const request = createEmptyRequest()
    request.headers = []
    const headers = buildRequestHeaders(
      request,
      [
        template('template-1', '通用', [
          row('template-1-1', 'X-Disabled', 'value', false),
          row('template-1-2', '   ', 'value'),
          row('template-1-3', 'X-Enabled', 'value')
        ])
      ],
      variables
    )

    expect(headers).toEqual({ 'X-Enabled': 'value' })
  })
})

describe('buildRequestUrl', () => {
  const variables = {
    baseUrl: 'https://api.example.com/v1/',
    host: 'https://other.example.com'
  }
  it('combines the selected prefix variable with the url path', () => {
    const request = createEmptyRequest({ urlPrefix: 'baseUrl', url: '/users' })
    expect(buildRequestUrl(request, variables)).toBe('https://api.example.com/v1/users')
  })

  it('supports relative paths and query suffixes', () => {
    expect(
      buildRequestUrl(createEmptyRequest({ urlPrefix: 'host', url: 'users' }), variables)
    ).toBe('https://other.example.com/users')
    expect(
      buildRequestUrl(createEmptyRequest({ urlPrefix: 'baseUrl', url: '?page=1' }), variables)
    ).toBe('https://api.example.com/v1?page=1')
  })

  it('keeps absolute urls untouched when a prefix is selected', () => {
    const request = createEmptyRequest({
      urlPrefix: 'baseUrl',
      url: 'https://absolute.example.com/health'
    })
    expect(buildRequestUrl(request, variables)).toBe('https://absolute.example.com/health')
  })

  it('keeps the previous behavior when no prefix is selected', () => {
    const request = createEmptyRequest({ url: '{{host}}/users' })
    expect(buildRequestUrl(request, variables)).toBe('https://other.example.com/users')
  })

  it('rejects missing or empty prefix variables', () => {
    expect(() =>
      buildRequestUrl(createEmptyRequest({ urlPrefix: 'missing', url: '/users' }), variables)
    ).toThrow('请求前缀变量「missing」未配置或未启用')
    expect(() =>
      buildRequestUrl(createEmptyRequest({ urlPrefix: 'empty', url: '/users' }), {
        ...variables,
        empty: ''
      })
    ).toThrow('请求前缀变量「empty」的值为空')
  })
})
