-- Ejerce: dos for sobre variables en un proceso registrado: suma de los 4 bytes de una palabra (checksum de 10 bits) y paridad XOR de 32 bits.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vl_checksum is
  port (
    clk    : in  std_logic;
    rst    : in  std_logic;
    valid  : in  std_logic;
    word   : in  std_logic_vector(31 downto 0);
    sum    : out std_logic_vector(9 downto 0);
    parity : out std_logic
  );
end entity vl_checksum;

architecture rtl of vl_checksum is
begin
  process (clk)
    variable s : unsigned(9 downto 0);
    variable p : std_logic;
  begin
    if rising_edge(clk) then
      if rst = '1' then
        sum    <= (others => '0');
        parity <= '0';
      elsif valid = '1' then
        s := (others => '0');
        for i in 0 to 3 loop
          s := s + unsigned(word(8 * i + 7 downto 8 * i));
        end loop;
        p := '0';
        for i in word'range loop
          p := p xor word(i);
        end loop;
        sum    <= std_logic_vector(s);
        parity <= p;
      end if;
    end if;
  end process;
end architecture rtl;
