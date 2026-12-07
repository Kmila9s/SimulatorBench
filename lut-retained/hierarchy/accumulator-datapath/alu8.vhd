-- Ejerce (sub-entidad): ALU de 8 bits con 4 operaciones (suma, resta, and, or) y bandera de cero.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity hi_alu8 is
  port (
    a, b : in  std_logic_vector(7 downto 0);
    op   : in  std_logic_vector(1 downto 0);
    y    : out std_logic_vector(7 downto 0);
    zero : out std_logic
  );
end entity hi_alu8;

architecture rtl of hi_alu8 is
  signal r : std_logic_vector(7 downto 0);
begin
  with op select r <=
    std_logic_vector(unsigned(a) + unsigned(b)) when "00",
    std_logic_vector(unsigned(a) - unsigned(b)) when "01",
    a and b                                     when "10",
    a or b                                      when others;

  y    <= r;
  zero <= '1' when r = x"00" else '0';
end architecture rtl;
