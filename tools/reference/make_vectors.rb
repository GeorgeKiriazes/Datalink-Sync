# Writes reference packets from the real timex_datalink_client library to tests/Datalink.Tests/vectors.json.
# Only needed when adding new cases. Usage: ruby make_vectors.rb <library folder> <output file>
# Needs the gem activemodel ~> 7.0.4. The serial, e-BRAIN word database and CRC gems are replaced by the stubs below.
require "json"
require "logger"
$LOADED_FEATURES.push("uart.rb", "mdb.rb", "crc.rb")
module Kernel
  alias_method :real_require, :require
  def require(name) = %w[uart mdb crc].include?(name) ? false : real_require(name)
end
module CRC
  def self.crc16_arc(text) = text.bytes.reduce(0) { |c, b| 8.times.reduce(c ^ b) { |v, _| v.odd? ? (v >> 1) ^ 0xa001 : v >> 1 } }
end
$LOAD_PATH.unshift File.join(ARGV[0], "lib")
require "timex_datalink_client"

C = TimexDatalinkClient
T1 = Time.new(2026, 12, 15, 18, 5, 42, "-05:00")
T2 = Time.new(1997, 9, 19, 2, 10, 7, "+00:00")
def hex(*models) = models.flat_map(&:packets).map { |p| p.pack("C*").unpack1("H*") }
out = {}

{ 1 => C::Protocol1, 3 => C::Protocol3, 4 => C::Protocol4 }.each do |n, m|
  e = m::Eeprom
  clocks = [[1, true, T1, "EST"], [2, false, T2, "gmt"]].flat_map do |z, h, t, name|
    n == 1 ? [m::Time.new(zone: z, is_24h: h, time: t), m::TimeName.new(zone: z, name: name)]
           : [m::Time.new(zone: z, is_24h: h, date_format: z == 1 ? "%_m-%d-%y" : "%y.%m.%d", time: t, name: name)]
  end
  out["clocks_#{n}"] = hex(m::Sync.new, m::Start.new, *clocks, m::End.new)
  out["alarms_#{n}"] = hex(m::Sync.new, m::Start.new,
    m::Alarm.new(number: 1, audible: true, time: Time.new(2026, 1, 1, 9, 0), message: "Sample"),
    m::Alarm.new(number: 5, audible: false, time: Time.new(2026, 1, 1, 23, 59), message: "long message~!"), m::End.new)
  out["database_#{n}"] = hex(m::Sync.new, m::Start.new, e.new(
    appointments: [e::Appointment.new(time: Time.new(2027, 1, 31, 10, 15), message: "Scuba diving \"rearm\" \\ [x]"),
                   e::Appointment.new(time: Time.new(2026, 12, 31, 23, 45), message: "a" * 40)],
    anniversaries: [e::Anniversary.new(time: Time.new(1977, 5, 1), anniversary: "Sample Birthday")],
    phone_numbers: [e::PhoneNumber.new(name: "Burdell George", number: "4045555555", type: "H"),
                    e::PhoneNumber.new(name: "Short", number: "911"),
                    e::PhoneNumber.new(name: "Twelve", number: "123456789012", type: "F")],
    lists: [e::List.new(list_entry: "Sample Task", priority: 1), e::List.new(list_entry: "No priority", priority: nil)],
    appointment_notification_minutes: 15), m::End.new)
  out["empty_database_#{n}"] = hex(m::Sync.new, m::Start.new, e.new, m::End.new)
  next if n == 1
  data = (0...67).map { |i| (i * 37 + 5) % 256 }.pack("C*")
  out["extras_#{n}"] = hex(m::Sync.new, m::Start.new, m::SoundOptions.new(hourly_chime: true, button_beep: false),
    m::SoundTheme.new(sound_theme_data: data), m::WristApp.new(wrist_app_data: data), m::End.new)
end

m = C::Protocol9
e = m::Eeprom
out["all_9"] = hex(m::Sync.new, m::Start.new, m::Time.new(zone: 1, is_24h: true, time: T1), m::TimeName.new(zone: 1, name: "EST"),
  m::Alarm.new(number: 10, audible: true, time: Time.new(2026, 1, 1, 6, 30), message: "Run twenty km today", month: 2, day: 29),
  e.new(phone_numbers: [e::PhoneNumber.new(name: "Burdell George", number: "4045555555", type: "H"),
                        e::PhoneNumber.new(name: "A very long name", number: "01144123456789", type: "W")]),
  m::SoundOptions.new(hourly_chime: true, button_beep: true), m::End.new)

m = C::Protocol6
e = m::Eeprom
out["all_6"] = hex(m::Sync.new, m::Start.new,
  m::Time.new(zone: 1, is_24h: true, date_format: "%_m-%d-%y", time: T1, name: "EST"),
  m::Time.new(zone: 2, is_24h: false, date_format: "%_d.%m.%y", time: T2, name: "GMT"),
  m::Alarm.new(number: 8, status: :armed, time: Time.new(2026, 1, 1, 6, 30), message: "Wake up ~ now"),
  e.new(phone_numbers: [e::PhoneNumber.new(name: "Burdell George", number: "4045555555", type: "H"),
                        e::PhoneNumber.new(name: "A very long name of someone", number: "01144123456789", type: "W")]),
  m::SoundScrollOptions.new(hourly_chime: true, button_beep: false), m::End.new)

m = C::Protocol7
e = m::Eeprom
out["all_7"] = hex(m::Sync.new, m::Start.new, e.new(calendar: e::Calendar.new(time: Time.new(2026, 12, 15, 18, 5, 42)),
  phone_numbers: [e::PhoneNumber.new(number: "8675309"), e::PhoneNumber.new(number: "911")]), m::End.new)

File.write(ARGV[1], JSON.pretty_generate(out))
puts out.map { |k, v| "#{k}: #{v.length} packets" }
