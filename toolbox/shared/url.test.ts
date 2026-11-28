import { describe, expect, it } from 'vitest'
import { joinUrlPrefix } from './url'

describe('joinUrlPrefix', () => {
  it('joins a prefix and a rooted path without duplicate slashes', () => {
    expect(joinUrlPrefix('https://api.example.com/v1/', '/users')).toBe(
      'https://api.example.com/v1/users'
    )
  })

  it('adds a slash for relative paths', () => {
    expect(joinUrlPrefix('https://api.example.com', 'users')).toBe(
      'https://api.example.com/users'
    )
  })

  it('keeps query and hash suffixes attached to the prefix', () => {
    expect(joinUrlPrefix('https://api.example.com/', '?page=1')).toBe(
      'https://api.example.com?page=1'
    )
    expect(joinUrlPrefix('https://api.example.com/', '#docs')).toBe(
      'https://api.example.com#docs'
    )
  })

  it('prefers absolute URLs over the prefix', () => {
    expect(joinUrlPrefix('https://api.example.com', 'https://other.example.com/users')).toBe(
      'https://other.example.com/users'
    )
  })

  it('handles empty values', () => {
    expect(joinUrlPrefix('', '/users')).toBe('/users')
    expect(joinUrlPrefix('https://api.example.com/', '')).toBe('https://api.example.com')
  })
})
